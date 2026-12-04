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
                ControllerContract.Protocol == 13 &&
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
            string banner = SessionMessages.ServerBanner(loaded);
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
            string h1 = SessionToken.Hash("alpha-token");
            string h2 = SessionToken.Hash("alpha-token");
            string h3 = SessionToken.Hash("beta-token");
            Check("token hashing is deterministic 64-hex and fixed-time equal rejects mismatches",
                h1.Length == 64 &&
                SessionToken.FixedTimeEquals(h1, h2) &&
                !SessionToken.FixedTimeEquals(h1, h3) &&
                !SessionToken.FixedTimeEquals(h1, h1.Substring(0, 63)) &&
                !SessionToken.FixedTimeEquals(h1, string.Empty));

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
                LocalLabAuthenticator.EvaluateAdmission(wrongTokenAdmission, remoteV4, SessionAccessMode.PrivateInternet, h1, 0, 30) == LabDenial
                    .InvalidToken &&
                LocalLabAuthenticator.EvaluateAdmission(LabAdmission.Current, remoteV4, SessionAccessMode.PrivateInternet, h1, 0, 30) == LabDenial
                    .InvalidToken);

            Check("PrivateInternet mode denies full session with ServerFull",
                LocalLabAuthenticator.EvaluateAdmission(validAdmission, remoteV4, SessionAccessMode.PrivateInternet, h1, 12, 12) == LabDenial.ServerFull);

            var badProto = validAdmission;
            badProto.protocol++;
            Check("protocol mismatch takes precedence over PrivateInternet token/full checks",
                LocalLabAuthenticator.EvaluateAdmission(badProto, remoteV4, SessionAccessMode.PrivateInternet, h1, 30, 12) == LabDenial.Protocol);

            // 6. DNS & IP endpoint resolution checks
            var literalPort = SessionEndpoint.Resolve("198.51.100.10:5055", 5000);
            var ipv6Port = SessionEndpoint.Resolve("[2001:db8::1]:5056", 5000);
            var wildcardReject = SessionEndpoint.Resolve("0.0.0.0", 5000);
            var dnsPreferV4 = SessionEndpoint.Resolve("lab.example.invalid", 5000,
                _ => new[] { IPAddress.Parse("2001:db8::2"), IPAddress.Parse("198.51.100.25") });
            var dnsFailure = SessionEndpoint.Resolve("nxdomain.example.invalid", 5000,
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
                bool occupied = !UdpPortProbe.TryCheckAvailable(heldPort, out string busyError);
                Check("occupied UDP port is detected synchronously before starting host/server",
                    occupied && !string.IsNullOrEmpty(busyError));
            }
            bool releasedOk = UdpPortProbe.TryCheckAvailable(heldPort, out _);
            Check("released UDP port becomes available again", releasedOk);

            ConfigParsingCases(Check, tempDir);
        }
        catch (Exception ex)
        {
            cases.Add(("setup/runtime " + ex, false));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }

        RegressionReport.Write("session-network-checks", "SessionNetworkContract", cases);
        RegressionReport.ThrowIfFailed(cases);
        return cases.Count + " session network checks passed";
    }

    // Characterization of argument/file parsing, role precedence and endpoint splitting.
    static void ConfigParsingCases(Action<string, bool> check, string tempDir)
    {
        SessionRuntimeConfig Load(params string[] args) => SessionConfig.LoadFromArguments(args, null, false, false, true);
        bool Fails(params string[] args) => !string.IsNullOrEmpty(Load(args).ConfigError);

        check("-port rejects zero and non-numeric values", Fails("-port", "0") && Fails("-port", "abc") && Load("-port", "6001").Port == 6001);
        check("-maxPlayers enforces 1..MaxPlayers", Fails("-maxPlayers", "0") && Fails("-maxPlayers", "31") && Load("-maxPlayers", "7").MaxPlayers == 7);
        check("-timeout enforces 1..60 seconds", Fails("-timeout", "0.5") && Fails("-timeout", "61") &&
            Fails("-timeout", "NaN") && Fails("-timeout", "Infinity") && Math.Abs(Load("-timeout", "7")
            .TimeoutSeconds - 7f) < 0.001f);
        check("-allowInternet accepts bare flag, true/1 and false/0 and rejects other values",
            Load("-allowInternet").AccessMode == SessionAccessMode.PrivateInternet &&
            Load("-allowInternet", "1").AccessMode == SessionAccessMode.PrivateInternet &&
            Load("-allowInternet", "false").AccessMode == SessionAccessMode.Loopback &&
            Load("-allowInternet", "0").AccessMode == SessionAccessMode.Loopback &&
            Fails("-allowInternet", "maybe"));

        var tokenCfg = Load("-token", "abc");
        check("-token needs a value and forces PrivateInternet on 0.0.0.0",
            Fails("-token") && tokenCfg.TokenConfigured && tokenCfg.AccessMode == SessionAccessMode.PrivateInternet && tokenCfg.BindAddress == "0.0.0.0" &&
            tokenCfg.RequiredTokenHash == SessionToken.Hash("abc") && tokenCfg.ClientTokenProof == tokenCfg.RequiredTokenHash);

        var remote = Load("-connect", "203.0.113.5:6000");
        var remoteWithPort = Load("-connect", "203.0.113.5:6000", "-port", "7000");
        var loopbackConnect = Load("-connect", "127.0.0.1");
        var builtClient = SessionConfig.LoadFromArguments(Array.Empty<string>(), null, false, false, false, "example.com:6001");
        var builtOverride = SessionConfig.LoadFromArguments(new[] { "-connect", "127.0.0.1" }, null, false, false, false, "example.com:6001");
        var builtServer = SessionConfig.LoadFromArguments(Array.Empty<string>(), null, true, false, false, "example.com:6001");
        var builtInvalid = SessionConfig.LoadFromArguments(Array.Empty<string>(), null, false, false, false, ":6001");
        check("built endpoint starts client and explicit roles override it",
            builtClient.Role == SessionBootRole.Client && builtClient.RemoteAddress == "example.com" && builtClient.Port == 6001 &&
            builtOverride.RemoteAddress == "127.0.0.1" && builtServer.Role == SessionBootRole.DedicatedServer && builtInvalid.HasError);
        check("-connect splits host and port, honours -port and keeps loopback targets in Loopback",
            remote.Role == SessionBootRole.Client && remote.RemoteAddress == "203.0.113.5" && remote.Port == 6000 && remote.AccessMode == SessionAccessMode
                .PrivateInternet &&
            remoteWithPort.Port == 7000 && loopbackConnect.AccessMode == SessionAccessMode.Loopback && Fails("-connect") && Fails("-config"));

        check("role precedence: server build/-server beats -host beats -connect; GUI is menu; editor/batch is auto",
            SessionConfig.LoadFromArguments(new[] { "-host", "-server" }, null, false, false, true).Role == SessionBootRole.DedicatedServer &&
            SessionConfig.LoadFromArguments(Array.Empty<string>(), null, true, false, false).Role == SessionBootRole.DedicatedServer &&
            SessionConfig.LoadFromArguments(new[] { "-host", "-connect", "10.0.0.2" }, null, false, false, true).Role == SessionBootRole.Host &&
            SessionConfig.LoadFromArguments(Array.Empty<string>(), null, false, false, false).Role == SessionBootRole.InteractiveMenu &&
            SessionConfig.LoadFromArguments(Array.Empty<string>(), null, false, true, false).Role == SessionBootRole.Auto);

        string FileCfg(string name, string json, params string[] extra)
        {
            string path = Path.Combine(tempDir, name);
            File.WriteAllText(path, json);
            return SessionConfig.LoadFromArguments(new[] { "-config", path }.Concat(extra).ToArray(), null, false, false, true).ConfigError;
        }
        string upperHash = SessionToken.Hash("zeta").ToUpperInvariant();
        var upperCfg = SessionConfig.LoadFromArguments(new[] { "-config", WriteTemp(tempDir, "upper.json", "{ \"tokenSha256\": \"" + upperHash + "\" }") },
            null, false, false, true);
        check("config file rejects unknown mode and out-of-range port; tokenSha256 is normalised to lowercase",
            !string.IsNullOrEmpty(FileCfg("mode.json", "{ \"mode\": \"Wan\" }")) &&
            !string.IsNullOrEmpty(FileCfg("port.json", "{ \"port\": 70000 }")) &&
            string.IsNullOrEmpty(upperCfg.ConfigError) && upperCfg.RequiredTokenHash == upperHash.ToLowerInvariant());

        string host, error;
        ushort port;
        bool plain = SessionEndpoint.TrySplit("lab.example:5001", 5000, out host, out port, out error) && host == "lab.example" && port == 5001;
        bool bare = SessionEndpoint.TrySplit("lab.example", 5000, out host, out port, out error) && host == "lab.example" && port == 5000;
        bool v6 = SessionEndpoint.TrySplit("[::1]:5002", 5000, out host, out port, out error) && host == "::1" && port == 5002;
        bool bad1 = !SessionEndpoint.TrySplit("[::1", 5000, out host, out port, out error);
        bool bad2 = !SessionEndpoint.TrySplit("lab.example:0", 5000, out host, out port, out error);
        bool bad3 = !SessionEndpoint.TrySplit(":5000", 5000, out host, out port, out error);
        check("host:port splitting handles names, IPv6 brackets and malformed input", plain && bare && v6 && bad1 && bad2 && bad3);
        check("fixed-time compare treats two empty values as equal", SessionToken.FixedTimeEquals(string.Empty, string.Empty));

        ushort parsedPort;
        int parsedMax;
        string formError;
        check("form port accepts 1..65535 with surrounding spaces and rejects zero, text and overflow",
            SessionFormParser.TryParsePort(" 5001 ", out parsedPort, out formError) && parsedPort == 5001 &&
            !SessionFormParser.TryParsePort("0", out parsedPort, out formError) && !string.IsNullOrEmpty(formError) &&
            !SessionFormParser.TryParsePort("abc", out parsedPort, out formError) &&
            !SessionFormParser.TryParsePort("70000", out parsedPort, out formError) &&
            !SessionFormParser.TryParsePort(null, out parsedPort, out formError));
        check("form max players accepts 1..MaxPlayers and rejects 0, MaxPlayers+1 and text",
            SessionFormParser.TryParseMaxPlayers("1", out parsedMax, out formError) && parsedMax == 1 &&
            SessionFormParser.TryParseMaxPlayers(ControllerContract.MaxPlayers.ToString(), out parsedMax, out formError) &&
            !SessionFormParser.TryParseMaxPlayers("0", out parsedMax, out formError) &&
            !SessionFormParser.TryParseMaxPlayers((ControllerContract.MaxPlayers + 1).ToString(), out parsedMax, out formError) &&
            !SessionFormParser.TryParseMaxPlayers("x", out parsedMax, out formError));
        bool everyFailureHasText = true;
        foreach (CombatFailure failure in Enum.GetValues(typeof(CombatFailure)))
        {
            everyFailureHasText &= !string.IsNullOrWhiteSpace(CombatFailureText.Describe(failure));
        }
        check("every combat failure has a player-facing explanation", everyFailureHasText);
        check("denial messages never expose the token and name the cause",
            SessionMessages.DescribeDenial(LabDenial.InvalidToken, PurrNet.Authentication.DenialKind.AuthenticatorRejected).Contains("Token") &&
            SessionMessages.DescribeDenial(LabDenial.ServerFull, PurrNet.Authentication.DenialKind.AuthenticatorRejected).Contains("lotada"));
    }

    static string WriteTemp(string dir, string name, string content)
    {
        string path = Path.Combine(dir, name);
        File.WriteAllText(path, content);
        return path;
    }
}
