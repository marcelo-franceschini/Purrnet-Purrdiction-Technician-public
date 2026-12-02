using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;

public static class SessionNetworkChecks
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/session-network-checks.xml");

        var cases = new List<(string name, bool pass)>();
        void Check(string name, bool pass) => cases.Add((name, pass));

        string tempDir = Path.Combine(Path.GetTempPath(), "capsule-session-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            // 1. Invariants & scene contracts remain intact after PrivateInternet runtime support
            ControllerContractValidator.ValidateLab();
            TrainingHudAuthoring.Validate();
            Check("scene validators remain green with PrivateInternet runtime layer", true);

            Check("protocol updated and LabDenial enum preserves existing wire values",
                ControllerContract.Protocol == 10 &&
                (byte)LabDenial.LocalOnly == 4 &&
                (byte)LabDenial.InvalidToken == 5 &&
                (byte)LabDenial.ServerFull == 6 &&
                ControllerContract.Fingerprint.Length == 64 &&
                CombatContract.Identity.Length > 0);

            // 2. CLI boot role precedence and no auto-start in interactive client
            var guiDefault = SessionConfig.LoadFromArguments(Array.Empty<string>(), Path.Combine(tempDir, "missing.json"), false, false, false);
            Check("desktop client defaults to interactive menu without loopback autostart",
                string.IsNullOrEmpty(guiDefault.ConfigError) &&
                guiDefault.Role == SessionBootRole.InteractiveMenu &&
                guiDefault.AccessMode == SessionAccessMode.Loopback);

            var smokeCfg = SessionConfig.LoadFromArguments(new[] { "-capsuleSmoke", "client1" }, null, false, false, true);
            Check("smoke flag yields completely to smoke harness",
                smokeCfg.DeferToSmokeHarness && string.IsNullOrEmpty(smokeCfg.ConfigError));

            var missingCfg = SessionConfig.LoadFromArguments(new[] { "-config", Path.Combine(tempDir, "does-not-exist.json") }, null, false, false, false);
            Check("explicit missing -config surfaces readable error", !string.IsNullOrEmpty(missingCfg.ConfigError));

            // 3. Config JSON + CLI override + token hashing without leaking secret
            string secret = "SenHa-Segura-2026!";
            string cfgPath = Path.Combine(tempDir, "server-config.json");
            File.WriteAllText(cfgPath,
                "{\n" +
                "  \"mode\": \"PrivateInternet\",\n" +
                "  \"port\": 5123,\n" +
                "  \"maxPlayers\": 12,\n" +
                "  \"sessionName\": \"Grupo Privado\",\n" +
                $"  \"token\": \"{secret}\",\n" +
                "  \"allowInternet\": true,\n" +
                "  \"timeoutSeconds\": 12\n" +
                "}\n");
            var loaded = SessionConfig.LoadFromArguments(new[] { "-server", "-config", cfgPath, "-port", "5454" }, null, true, false, true);
            string banner = LabSessionBootstrap.FormatServerBanner(loaded);
            Check("JSON config + CLI override loads PrivateInternet policy and never logs raw token",
                string.IsNullOrEmpty(loaded.ConfigError) &&
                loaded.Role == SessionBootRole.DedicatedServer &&
                loaded.AccessMode == SessionAccessMode.PrivateInternet &&
                loaded.Port == 5454 &&
                loaded.MaxPlayers == 12 &&
                loaded.TokenConfigured &&
                banner.Contains("tokenConfigured=True") &&
                !banner.Contains(secret));

            string badHashPath = Path.Combine(tempDir, "bad-hash.json");
            File.WriteAllText(badHashPath, "{ \"tokenSha256\": \"not-hex\" }");
            var badHashCfg = SessionConfig.LoadFromArguments(new[] { "-config", badHashPath }, null, false, false, false);
            Check("invalid tokenSha256 in JSON is rejected explicitly", !string.IsNullOrEmpty(badHashCfg.ConfigError));

            // 4. Token hashing and constant-time equality
            string h1 = SessionConfig.HashToken("alpha-token");
            string h2 = SessionConfig.HashToken("alpha-token");
            string h3 = SessionConfig.HashToken("beta-token");
            Check("token hashing is deterministic 64-hex and fixed-time equal rejects mismatches",
                h1.Length == 64 &&
                SessionConfig.FixedTimeEquals(h1, h2) &&
                !SessionConfig.FixedTimeEquals(h1, h3) &&
                !SessionConfig.FixedTimeEquals(h1, h1.Substring(0, 63)) &&
                !SessionConfig.FixedTimeEquals(h1, string.Empty));

            // 5. Admission evaluator checks (Loopback vs PrivateInternet, Token, ServerFull, Contract precedence)
            var validAdmission = LabAdmission.Current;
            validAdmission.tokenProof = h1;
            IPAddress loopback = IPAddress.Parse("127.0.0.1");
            IPAddress loopbackV6 = IPAddress.Parse("::1");
            IPAddress mappedLoopback = IPAddress.Parse("::ffff:127.0.0.1");
            IPAddress remoteV4 = IPAddress.Parse("203.0.113.42");

            Check("loopback mode allows IPv4, IPv6, and IPv4-mapped loopback peers",
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, loopback, SessionAccessMode.Loopback, string.Empty, 0, 30) == LabDenial.None &&
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, loopbackV6, SessionAccessMode.Loopback, string.Empty, 0, 30) == LabDenial.None &&
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, mappedLoopback, SessionAccessMode.Loopback, string.Empty, 0, 30) == LabDenial.None);

            Check("loopback mode denies non-loopback address with LocalOnly",
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, remoteV4, SessionAccessMode.Loopback, string.Empty, 0, 30) == LabDenial.LocalOnly);

            Check("PrivateInternet mode allows remote peer with valid token and available capacity",
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, remoteV4, SessionAccessMode.PrivateInternet, h1, 3, 12) == LabDenial.None);

            var wrongTokenAdmission = validAdmission;
            wrongTokenAdmission.tokenProof = h3;
            Check("PrivateInternet mode denies wrong or missing token with InvalidToken",
                LocalLabAuthenticator.EvaluateAdmission(wrongTokenAdmission, remoteV4, SessionAccessMode.PrivateInternet, h1, 0, 30) == LabDenial.InvalidToken &&
                LocalLabAuthenticator.EvaluateAdmission(LabAdmission.Current, remoteV4, SessionAccessMode.PrivateInternet, h1, 0, 30) == LabDenial.InvalidToken);

            Check("PrivateInternet mode denies full session with ServerFull",
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, remoteV4, SessionAccessMode.PrivateInternet, h1, 12, 12) == LabDenial.ServerFull);

            var badProto = validAdmission;
            badProto.protocol++;
            Check("protocol mismatch takes precedence over PrivateInternet token/full checks",
                LocalLabAuthenticator.EvaluateAdmission(badProto, remoteV4, SessionAccessMode.PrivateInternet, h1, 30, 12) == LabDenial.Protocol);

            // 6. DNS & IP endpoint resolution checks
            var literalPort = SessionConfig.ResolveEndpoint("198.51.100.10:5055", 5000);
            var ipv6Port = SessionConfig.ResolveEndpoint("[2001:db8::1]:5056", 5000);
            var wildcardReject = SessionConfig.ResolveEndpoint("0.0.0.0", 5000);
            var dnsPreferV4 = SessionConfig.ResolveEndpoint("lab.example.invalid", 5000,
                _ => new[] { IPAddress.Parse("2001:db8::2"), IPAddress.Parse("198.51.100.25") });
            var dnsFailure = SessionConfig.ResolveEndpoint("nxdomain.example.invalid", 5000,
                _ => throw new SocketException((int)SocketError.HostNotFound));

            Check("endpoint resolver handles host:port, [ipv6]:port, wildcard block, IPv4 DNS preference, and DNS errors",
                literalPort.Success && literalPort.ResolvedAddress == "198.51.100.10" && literalPort.Port == 5055 &&
                ipv6Port.Success && ipv6Port.ResolvedAddress == "2001:db8::1" && ipv6Port.Port == 5056 &&
                !wildcardReject.Success &&
                dnsPreferV4.Success && dnsPreferV4.ResolvedAddress == "198.51.100.25" &&
                !dnsFailure.Success && !string.IsNullOrEmpty(dnsFailure.ErrorMessage));

            // 7. Real OS UDP port collision detection
            ushort heldPort;
            using (var holder = new UdpClient(new IPEndPoint(IPAddress.Any, 0)))
            {
                heldPort = (ushort)((IPEndPoint)holder.Client.LocalEndPoint).Port;
                bool occupied = !LabSessionBootstrap.TryCheckUdpPortAvailable(heldPort, out string busyError);
                Check("occupied UDP port is detected synchronously before starting host/server",
                    occupied && !string.IsNullOrEmpty(busyError));
            }
            bool releasedOk = LabSessionBootstrap.TryCheckUdpPortAvailable(heldPort, out _);
            Check("released UDP port becomes available again", releasedOk);
        }
        catch (Exception ex)
        {
            cases.Add(("setup/runtime " + ex, false));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }

        File.WriteAllLines("TestResults/session-network-checks.txt", cases.Select(c => (c.pass ? "PASS " : "FAIL ") + c.name));
        using (var xml = XmlWriter.Create("TestResults/session-network-checks.xml", new XmlWriterSettings { Indent = true }))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name", "SessionNetworkContract");
            xml.WriteAttributeString("tests", cases.Count.ToString());
            xml.WriteAttributeString("failures", cases.Count(c => !c.pass).ToString());
            foreach (var c in cases)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name", c.name);
                if (!c.pass) xml.WriteElementString("failure", c.name);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }

        if (cases.Any(c => !c.pass))
        {
            throw new InvalidOperationException(string.Join("\n", cases.Where(c => !c.pass).Select(c => c.name)));
        }
        return cases.Count + " session network checks passed";
    }
}
