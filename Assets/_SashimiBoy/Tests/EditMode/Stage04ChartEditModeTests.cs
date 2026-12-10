using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Stage04ChartEditModeTests
    {
        const string Authoring = "SashimiBoy.EditorTools.Stage04ChartAuthoring";
        const string Analysis = "Docs/Development/STAGE04_RHYTHM_ANALYSIS.json";
        const string Music = "Assets/_SashimiBoy/Audio/Music/Stage_04_Mullet/mullet.wav";
        const string Generated = "Assets/_SashimiBoy/Data/Generated/Stage04PlayableChart.asset";
        const string SourceHash = "7675f378909922379033eb7a100102b5753967d40fcadd79219798cad395b410";
        static readonly int[] Counts = {24,32,32,1,32,36,16,16};
        static readonly int[] Required = {17,23,23,1,23,26,12,12};
        ScriptableObject chart;
        string json;
        AudioClip clip;
        static object Get(object target,string field)=>RuntimeReflection.GetField(target,field);
        static void Set(object target,string field,object value)=>RuntimeReflection.SetField(target,field,value);
        IList Phases=>(IList)Get(chart,"phases");
        static double[] Notes(object phase)=>(double[])Get(phase,"noteTimesMs");
        static void Validate(object target)=>RuntimeReflection.Invoke(target,"Validate");
        static ScriptableObject Compile(string text,AudioClip audio)=>(ScriptableObject)RuntimeReflection.InvokeStatic(Authoring,"Compile",text,audio);

        [SetUp]
        public void SetUp()
        {
            json=File.ReadAllText(Analysis);
            clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Music);
            Assert.That(clip,Is.Not.Null,"Materialize the approved raw WAV before chart authoring/tests.");
            chart=Compile(json,clip);
        }
        [TearDown] public void TearDown(){if(chart!=null)UnityEngine.Object.DestroyImmediate(chart);}

        [Test]
        public void SourceIdentity_BindsExactFullRawWavAndExistingSharedChartRuntime()
        {
            Assert.That(new FileInfo(Music).Length,Is.EqualTo(37192720L));
            using(var stream=File.OpenRead(Music)) using(var sha=SHA256.Create())
                Assert.That(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant(),Is.EqualTo(SourceHash));
            Assert.That(clip.length,Is.EqualTo(193.64f).Within(.01f));
            Assert.That(chart.GetType().BaseType,Is.EqualTo(RuntimeReflection.RuntimeType("SashimiBoy.Stage03Chart")));
            Assert.That(Get(chart,"sourceSha256"),Is.EqualTo(SourceHash));
            Assert.That(Get(chart,"bpm"),Is.EqualTo(104f));
            Assert.DoesNotThrow(()=>Validate(chart));
        }

        [Test]
        public void ApprovedEightPhaseSchedule_HasExactQuotasFlipAndTwoTwelveSliceGates()
        {
            Assert.That(Phases.Count,Is.EqualTo(8));
            double previous=-280,previousEnd=-250;
            for(int i=0;i<8;i++)
            {
                var notes=Notes(Phases[i]);double end=(double)Get(Phases[i],"endTimeMs");
                Assert.That(notes.Length,Is.EqualTo(Counts[i]));
                Assert.That(Get(Phases[i],"requiredHits"),Is.EqualTo(Required[i]));
                Assert.That(notes[0]-previousEnd,Is.GreaterThanOrEqualTo(250d));
                foreach(double note in notes){Assert.That(note-previous,Is.GreaterThanOrEqualTo(280d));previous=note;}
                Assert.That(end-notes.Last(),Is.GreaterThanOrEqualTo(1000d));previousEnd=end;
            }
            Assert.That(Phases.Cast<object>().Sum(p=>Notes(p).Length),Is.EqualTo(189));
            Assert.That(Notes(Phases[3]),Is.EqualTo(new[]{80125d}));
            Assert.That(Notes(Phases[7]).Last(),Is.EqualTo(187475d));
            Assert.That(193640d-previous,Is.GreaterThanOrEqualTo(3000d));
        }

        [Test]
        public void ContinuousMap_HasQuarterPulsesAcrossEverySectionGap_AndInheritedPhaseInterpolation()
        {
            var beats=(double[])Get(chart,"beatTimesMs");
            Assert.That(beats.Length,Is.GreaterThan(300));
            var gaps=beats.Skip(1).Zip(beats,(b,a)=>b-a).ToArray();
            Assert.That(gaps.Min(),Is.GreaterThanOrEqualTo(500d));Assert.That(gaps.Max(),Is.LessThanOrEqualTo(650d));
            for(int p=0;p<7;p++)
            {
                double last=Notes(Phases[p]).Last(),next=Notes(Phases[p+1])[0];
                Assert.That(beats.Count(t=>t>last&&t<next),Is.GreaterThan(0),"phase gap "+p);
            }
            for(int i=0;i<beats.Length-1;i+=17)
            {
                Assert.That(RuntimeReflection.Invoke(chart,"BeatPhase01",beats[i]),Is.EqualTo(0f));
                Assert.That((float)RuntimeReflection.Invoke(chart,"BeatPhase01",(beats[i]+beats[i+1])/2d),Is.EqualTo(.5f).Within(.00001f));
            }
        }

        [Test]
        public void DeterministicCompiler_ProducesSameSerializedData_AndGeneratedAssetMatches()
        {
            var second=Compile(json,clip);
            try{Assert.That(JsonUtility.ToJson(second),Is.EqualTo(JsonUtility.ToJson(chart)));}
            finally{UnityEngine.Object.DestroyImmediate(second);}
            var generated=AssetDatabase.LoadAssetAtPath(Generated,RuntimeReflection.RuntimeType("SashimiBoy.Stage04Chart"));
            Assert.That(generated,Is.Not.Null,"Run Stage04ChartAuthoring.BuildChart via the authoritative Stage4 generator.");
            Assert.DoesNotThrow(()=>Validate(generated));
            Assert.That(Get(generated,"beatTimesMs"),Is.EqualTo(Get(chart,"beatTimesMs")));
            var saved=(IList)Get(generated,"phases");
            for(int i=0;i<8;i++)
            {
                Assert.That(Notes(saved[i]),Is.EqualTo(Notes(Phases[i])));
                Assert.That(Get(saved[i],"endTimeMs"),Is.EqualTo(Get(Phases[i],"endTimeMs")));
                Assert.That(Get(saved[i],"requiredHits"),Is.EqualTo(Get(Phases[i],"requiredHits")));
            }
        }

        [TestCase("source")][TestCase("spacing")][TestCase("tail")][TestCase("gate")]
        [TestCase("turn")][TestCase("slice")][TestCase("nan")][TestCase("finalTail")]
        [TestCase("missingMap")][TestCase("mapGap")][TestCase("mapNan")]
        [TestCase("oneMillisecondNoteDrift")][TestCase("oneMillisecondMapDrift")]
        public void RuntimeValidator_RejectsBrokenOrUnapprovedTiming(string defect)
        {
            var notes=Notes(Phases[0]);var beats=(double[])Get(chart,"beatTimesMs");
            switch(defect)
            {
                case "source":Set(chart,"sourceSha256",new string('0',64));break;
                case "spacing":notes[1]=notes[0]+279;break;
                case "tail":Set(Phases[0],"endTimeMs",notes.Last()+999);break;
                case "gate":Set(Phases[0],"requiredHits",16);break;
                case "turn":Set(Phases[3],"noteTimesMs",new[]{80125d,80700d});break;
                case "slice":Set(Phases[6],"noteTimesMs",Notes(Phases[6]).Take(15).ToArray());break;
                case "nan":notes[1]=double.NaN;break;
                case "finalTail":Notes(Phases[7])[15]=190641;break;
                case "missingMap":Set(chart,"beatTimesMs",new[]{100d,700d});break;
                case "mapGap":beats[10]=beats[9]+700d;break;
                case "mapNan":beats[10]=double.NaN;break;
                case "oneMillisecondNoteDrift":notes[5]+=1;break;
                case "oneMillisecondMapDrift":beats[20]+=1;break;
            }
            var ex=Assert.Throws<TargetInvocationException>(()=>Validate(chart));
            Assert.That(ex.InnerException,Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void Compiler_RejectsSourceMismatch_AndDoesNotMutateGeneratedAsset()
        {
            string before=File.Exists(Generated)?FileHash(Generated):null;
            var ex=Assert.Throws<TargetInvocationException>(()=>Compile(json.Replace(SourceHash,new string('0',64)),clip));
            Assert.That(ex.InnerException,Is.TypeOf<InvalidDataException>());
            Assert.That(File.Exists(Generated)?FileHash(Generated):null,Is.EqualTo(before));
        }

        [TestCase("tempoAnchors")][TestCase("beatTimesMs")]
        public void Compiler_RejectsMissingTempoEvidence(string field)
        {
            string changed=json.Replace("\""+field+"\"", "\"missingEvidence\"");
            Assert.That(changed,Is.Not.EqualTo(json));
            var ex=Assert.Throws<TargetInvocationException>(()=>Compile(changed,clip));
            Assert.That(ex.InnerException,Is.TypeOf<InvalidDataException>());
        }

        [Test]
        public void Compiler_RederivesMapFromAnchors_InsteadOfTrustingStoredBeatArray()
        {
            string changed=json.Replace("\"eighthIndex\": 0", "\"eighthIndex\": 1");
            Assert.That(changed,Is.Not.EqualTo(json));
            var ex=Assert.Throws<TargetInvocationException>(()=>Compile(changed,clip));
            Assert.That(ex.InnerException,Is.TypeOf<InvalidDataException>());
        }

        [Test]
        public void FullSourceContract_RejectsAClippedAudioClipWithOtherwiseValidAnalysis()
        {
            var shortClip=AudioClip.Create("Issue92 short source negative fixture",4800,2,48000,false);
            try
            {
                var ex=Assert.Throws<TargetInvocationException>(()=>Compile(json,shortClip));
                Assert.That(ex.InnerException,Is.TypeOf<InvalidOperationException>());
            }
            finally{UnityEngine.Object.DestroyImmediate(shortClip);}
        }

        [Test]
        public void LegacyStage3AnalysisAndChartBytes_StayFrozen()
        {
            Assert.That(FileHash("Docs/Development/STAGE03_RHYTHM_ANALYSIS.json"),Is.EqualTo("e133117de34e2611f2cb31a3ca68ad70167699cec921864b82cb65af82b55958"));
            Assert.That(FileHash("Assets/_SashimiBoy/Data/Generated/Stage03PlayableChart.asset"),Is.EqualTo("2f65d75f5dca718a04fbec385eebac322db5e93eac583c7750e1fa450fac8660"));
        }
        static string FileHash(string path)
        {
            using(var input=File.OpenRead(path))using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
        }
    }
}
