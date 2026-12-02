using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CapsuleGame.Combat;

public static class ToolingChecks
{
    public static string Run()
    {
        var preference = new ParrelSync.ListOfStringsPreference("unused-verification-key");
        var cases = new List<(string name, bool pass)>
        {
            ("unset optional folders do not link the project root", preference.Deserialize("").Count == 0),
            ("trailing separator does not create a root entry", preference.Deserialize("/Audio|||").SequenceEqual(new[] { "/Audio" })),
            ("blank optional folders are ignored", preference.Deserialize(" |||\t|||").Count == 0),
            ("distinct optional folders retain their paths", preference.Deserialize("/Audio|||/Data|||").SequenceEqual(new[] { "/Audio", "/Data" })),
            ("combat probe keeps ConeBreath observation at several metres", NetworkCombatProbe.ProbeApproachDistance(AbilityDefinitions.Get(AbilityDefinitionId.ConeBreath))==4f),
            ("combat probe keeps melee observation inside safe range", NetworkCombatProbe.ProbeApproachDistance(AbilityDefinitions.Get(AbilityDefinitionId.Slash))<=1.25f),
            ("combat probe expects zero damage below charge minimum", NetworkCombatProbe.ExpectedChargedDamage(40,11)==0),
            ("combat probe expects ten damage at charge minimum", NetworkCombatProbe.ExpectedChargedDamage(40,12)==10),
            ("combat probe expects partial rather than full damage", NetworkCombatProbe.ExpectedChargedDamage(40,36)==25),
            ("combat probe caps charge damage at maximum", NetworkCombatProbe.ExpectedChargedDamage(40,60)==40&&NetworkCombatProbe.ExpectedChargedDamage(40,72)==40)
        };
        var delayed=new NetworkCombatProbe.InputPulse(.12);
        cases.Add(("delayed callback starts one pulse after the old time window",!delayed.Sample(.4,false)&&delayed.Sample(.9,false)));
        cases.Add(("pulse remains held until capture acknowledges Press",delayed.Sample(1.1,false)&&!delayed.Released));
        cases.Add(("captured pulse releases once after its duration",!delayed.Sample(1.11,true)&&delayed.Released));
        cases.Add(("late polling cannot create a second pulse",!delayed.Sample(3,false)&&delayed.StartedAt==.9));
        var stalled=new NetworkCombatProbe.InputPulse(.12);
        stalled.Sample(.5,false);
        cases.Add(("missing capture times out rather than reporting a gameplay failure",!stalled.Sample(1.51,false)&&stalled.TimedOut&&!stalled.Released));
        Directory.CreateDirectory("TestResults");
        using (var xml = XmlWriter.Create("TestResults/tooling-checks.xml", new XmlWriterSettings { Indent = true }))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name", "EditorToolingRegression");
            xml.WriteAttributeString("tests", cases.Count.ToString());
            xml.WriteAttributeString("failures", cases.Count(item => !item.pass).ToString());
            foreach (var item in cases)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name", item.name);
                if (!item.pass)
                    xml.WriteElementString("failure", item.name);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        if (cases.Any(item => !item.pass))
            throw new InvalidOperationException("Editor tooling regression failed.");
        return $"{cases.Count} Editor tooling checks passed";
    }
}
