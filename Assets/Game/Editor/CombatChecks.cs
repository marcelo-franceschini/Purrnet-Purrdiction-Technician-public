using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class CombatChecks
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run combat regression in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/combat-checks.xml");
        File.Delete("TestResults/combat-checks.txt");
        var results=new List<(string name,bool pass,string detail)>();
        void Check(string name,bool pass,string detail="")
        {
            results.Add((name,pass,detail));
        }
        var authored=SceneManager.GetActiveScene();
        Scene fixture=default;
        try
        {
            CombatContractValidator.ValidateLab();
            fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var checks=new CombatChecksFixture(results,new Vector3(-15,.04f,-12));
            AbilityAcceptanceChecks(checks);
            DenialRewindAndVictimChecks(checks);
            ChannelChecks(checks);
            ChannelAndStatusChecks(checks);
            QueryAndShapeChecks(checks);
            FaultInjectionChecks(checks);
        }
        catch(Exception e)
        {
            Check("setup/runtime",false,e.ToString());
        }
        finally
        {
            if(fixture.IsValid())EditorSceneManager.CloseScene(fixture,true);
            if(authored.IsValid())SceneManager.SetActiveScene(authored);
        }
        int failures=0;
        var lines=new List<string>();
        foreach(var result in results)
        {
            if(!result.pass)failures++;
            lines.Add((result.pass?"PASS ":"FAIL ")+result.name+": "+result.detail);
        }
        string summary=$"{results.Count-failures}/{results.Count} combat checks passed";
        File.WriteAllText("TestResults/combat-checks.txt",summary+"\n"+string.Join("\n",lines));
        using(var xml=XmlWriter.Create("TestResults/combat-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name","CombatRegression");
            xml.WriteAttributeString("tests",results.Count.ToString());
            xml.WriteAttributeString("failures",failures.ToString());
            xml.WriteStartElement("properties");
            foreach(var property in new[]{("release",ControllerContract.Release),("configuration",ControllerContract.Fingerprint),("utc",DateTime.UtcNow
                .ToString("O"))})
            {
                xml.WriteStartElement("property");
                xml.WriteAttributeString("name",property.Item1);
                xml.WriteAttributeString("value",property.Item2);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            foreach(var result in results)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name",result.name);
                if(!result.pass)xml.WriteElementString("failure",result.detail);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        if(failures>0)throw new InvalidOperationException(summary+"\n"+string.Join("\n",lines.FindAll(s=>s.StartsWith("FAIL"))));
        return summary;
    }
    // Shared by the regression chunks: one place builds commands and inputs, and steps the ability state with the fixture position.
    sealed class CombatChecksFixture
    {
        readonly List<(string name,bool pass,string detail)> _results;
        public readonly Vector3 Position;

        public CombatChecksFixture(List<(string name,bool pass,string detail)> results,Vector3 position)
        {
            _results=results;
            Position=position;
        }

        public void Check(string name,bool pass,string detail="")=>_results.Add((name,pass,detail));

        public CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>new CombatCommand {ability=id,sequence=seq,
            life=1,tick=tick,trigger=trigger,point=Position+Vector3.forward*5,validAim=true};

        public CombatInput Input(CombatCommand c)=>new CombatInput {count=1,a=c};

        // These fixtures isolate existing skill mechanics with the requested skill
        // already equipped. EquipmentChecks tests actual equip/permission transitions.
        public void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
        {
            if(input.count>0&&CombatContract.Primary(input.a.ability))s.equipped=input.a.ability;
            AbilitySimulation.Begin(ref s,input,sample,tick,Position,jump,dash,false,Math.Max(0,(double)tick-3));
        }
    }

    public static void RunBatch()
    {
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        Debug.Log(Run());
    }
}
