using System;
namespace SashimiBoy
{
    // Rhythm resolution never stops at the work quota. Geometry progress is
    // capped separately; every authored note contributes to score and misses.
    public sealed class Stage03RunState
    {
        public const int PhaseCount=8, FirstSlicePhase=6, SlicesPerFillet=12;
        private int[] opportunities={20,20,20,1,20,20,20,20};
        public int Phase {get;private set;}
        public int Hits {get;private set;}
        public int ResolvedNotes {get;private set;}
        public bool WaitingForTurn=>false;
        public bool Turned {get;private set;}
        public bool Failed {get;private set;}
        public bool Completed=>Phase==opportunities.Length;
        public int FirstSlice {get;private set;} = FirstSlicePhase;
        public int SliceCount {get;private set;} = SlicesPerFillet;
        public int SurfaceIndex(int phase)
        {
            int index=phase-FirstSlice;
            return index>=0 && index<Slices.Length ? index : -1;
        }
        public int CurrentSurface => SurfaceIndex(Phase);
        public int[] Slices {get;private set;}=new int[2];
        public int TotalSlices { get { int count=0; foreach(int n in Slices) count+=n; return count; } }
        public int NoteCount=>Completed?0:opportunities[Phase];
        public int RequiredHits=>Completed?0:(int)Math.Ceiling(NoteCount*.7d);
        public bool PhaseSatisfied=>!Completed&&Hits>=RequiredHits;
        public int TurnPhase { get; private set; } = 3;
        public void Configure(int[] counts) => ConfigureSections(counts, 3);
        public void ConfigureMackerel(int[] counts) => ConfigureSections(counts, Stage05Chart.MackerelTurnPhase);

        internal static int FirstSliceFor(int stage) => stage switch
        {
            6 => 10, 7 => 9, 8 => 7,
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };

        public void ConfigureLateStage(int stage, int[] counts)
        {
            if (stage < 6 || stage > 8) throw new ArgumentOutOfRangeException(nameof(stage));
            int first = FirstSliceFor(stage), surfaces = stage == 7 ? 2 : 4, pieces = 24 / surfaces;
            if (counts == null || counts.Length != LateStageChart.SectionCountFor(stage) ||
                Array.Exists(counts, n => n < 1) ||
                (stage == 7 && (counts[5] != 2 || counts[6] != 1 || counts[7] != 2)))
                throw new ArgumentException("Invalid late-stage chart.");
            for (int i=first; i<first+surfaces; i++)
                if (Stage03Chart.RequiredHitsFor(counts[i]) < pieces)
                    throw new ArgumentException("The work section cannot produce every slice.");
            FirstSlice=first; SliceCount=pieces; Slices=new int[surfaces];
            TurnPhase = stage == 7 ? LateStageChart.SoleTurnPhase : int.MaxValue;
            opportunities=(int[])counts.Clone();
            Reset();
        }

        private void ConfigureSections(int[] counts, int turnPhase)
        {
            if(counts==null||counts.Length!=PhaseCount||Array.Exists(counts,n=>n<1)||
               counts[turnPhase]!=1||Math.Ceiling(counts[6]*.7d)<12||Math.Ceiling(counts[7]*.7d)<12)
                throw new ArgumentException("Eight complete rhythm sections, one turnover and two twelve-slice quotas are required.");
            FirstSlice=FirstSlicePhase; SliceCount=SlicesPerFillet;
            if(Slices.Length!=2)Slices=new int[2];
            TurnPhase=turnPhase; opportunities=(int[])counts.Clone();Reset();
        }
        public bool TryHit()
        {
            if(Failed||Completed||ResolvedNotes>=NoteCount||(Phase>TurnPhase&&!Turned))return false;
            Hits++;ResolvedNotes++;
            int owner=CurrentSurface;
            if(owner>=0) Slices[owner]=Math.Min(SliceCount,Hits*SliceCount/RequiredHits);
            return true;
        }
        public bool TryMiss()
        {
            if(Failed||Completed||ResolvedNotes>=NoteCount)return false;
            ResolvedNotes++;return true;
        }
        public bool TryAdvance()
        {
            if(Failed||Completed||ResolvedNotes!=NoteCount||!PhaseSatisfied)return false;
            if(Phase==TurnPhase)Turned=true;
            if(Phase==opportunities.Length-1&&TotalSlices!=24)return false;
            Phase++;Hits=ResolvedNotes=0;return true;
        }
        public void Fail(){if(!Completed)Failed=true;}
        // Compatibility entry point now restarts the entire stage, never a section.
        public bool RetryPhase(){if(!Failed)return false;Reset();return true;}
        public void Reset(){Phase=Hits=ResolvedNotes=0;Turned=Failed=false;Array.Clear(Slices,0,Slices.Length);}
    }
}
