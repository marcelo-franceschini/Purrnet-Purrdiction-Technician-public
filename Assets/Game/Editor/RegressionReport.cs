using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

/// <summary>
/// The report every regression suite leaves in TestResults: a plain-text list and a JUnit file that
/// Scripts/capsule/common.py (assert_junit) validates. Suite and file names are part of that contract.
/// </summary>
public static class RegressionReport
{
    public const string Directory = "TestResults";

    /// <summary>Writes TestResults/&lt;fileStem&gt;.txt and TestResults/&lt;fileStem&gt;.xml for the given cases.</summary>
    public static void Write(string fileStem, string suiteName, IReadOnlyList<(string name, bool pass)> cases)
    {
        System.IO.Directory.CreateDirectory(Directory);
        File.WriteAllLines(Path.Combine(Directory, fileStem + ".txt"), cases.Select(c => (c.pass ? "PASS " : "FAIL ") + c.name));
        using (var xml = XmlWriter.Create(Path.Combine(Directory, fileStem + ".xml"), new XmlWriterSettings { Indent = true }))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name", suiteName);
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
    }

    /// <summary>Fails the batch run when any case failed; the message lists the failing names unless one is given.</summary>
    public static void ThrowIfFailed(IReadOnlyList<(string name, bool pass)> cases, string message = null)
    {
        if (cases.Any(c => !c.pass))
            throw new InvalidOperationException(message ?? string.Join("\n", cases.Where(c => !c.pass).Select(c => c.name)));
    }
}
