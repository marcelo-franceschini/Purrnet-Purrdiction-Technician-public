using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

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
            ("distinct optional folders retain their paths", preference.Deserialize("/Audio|||/Data|||").SequenceEqual(new[] { "/Audio", "/Data" }))
        };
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
