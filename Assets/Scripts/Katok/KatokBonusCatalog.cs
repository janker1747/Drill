using System;
using UnityEngine;

public enum KatokBonusKind { Motor=0, Turbo=1, Ice=2, Slime=3, Drain=4, Heat=5, Mark=6, Damage=7 }

[CreateAssetMenu(menuName="Drill/Katok bonus catalog")]
public sealed class KatokBonusCatalog : ScriptableObject
{
    [Serializable] public sealed class Entry
    {
        public KatokBonusKind kind;
        public string title;
        public Sprite icon;
        public Color color=Color.cyan;
        public float normalPower,strongPower,normalDuration,strongDuration;
        public float Power(int rank)=>rank>=2?strongPower:normalPower;
        public float Duration(int rank)=>rank>=2?strongDuration:normalDuration;
    }
    public Entry[] entries=new Entry[8];
    [Tooltip("Absolute depths before the repeating interval cycle.")]
    public float[] openingMilestones={400,500,700,900,1000};
    [Tooltip("Distances between later spins, repeated in order after the last opening depth.")]
    public float[] repeatingIntervals={500,200,300};
    [Tooltip("Fallback uniform spacing when Repeating Intervals is empty.")]
    [Min(1)] public float milestoneMeters=1000;
    [Min(.5f)] public float spinSeconds=1.8f;
    [Min(.2f)] public float resultSeconds=1.5f;
    [Min(.1f)] public float entranceSeconds=.32f;
    [Min(.1f)] public float exitSeconds=.28f;
    [Range(0,1)] public float pairChance=.35f;
    [Range(0,1)] public float tripleChance=.05f;
    [Range(0,1)] public float missChanceIncrease=.15f;
    [Min(1)] public float maximumSpeedMultiplier=1.65f;
    [Min(3)] public float rocketCooldown=18;
    [Min(0)] public float firstRocketDelay=2;
    [Range(1,5)] public int maximumRocketsPerSalvo=5;
    [Min(.05f)] public float salvoGap=.25f;
    [Min(3)] public float turboCooldown=14;
    [Min(.3f)] public float warningSeconds=1;
    [Min(.2f)] public float rocketWarningSeconds=.65f;
    [Min(.2f)] public float rocketMinWarning=.3f;
    [Min(.1f)] public float abilityGap=3;
    [Min(1)] public float rocketSpeed=60;
    [Min(.1f)] public float rocketLifetime=3;
    [Min(.1f)] public float rocketMinimumFlight=.2f;
    [Min(.1f)] public float rocketPreferredFlight=.55f;
    [Range(0,8)] public int rocketLeadCells=6;
    [Range(.15f,.49f)] public float rocketImpactRadiusCells=.42f;
    [Min(0)] public float rocketArcHeight=2;
    [Min(0)] public float freezeImmunitySeconds=2;
    public Sprite[] exhaustFrames;
    public Sprite[] rocketImpactFrames;
    double RegularSpacing=>float.IsNaN(milestoneMeters)||float.IsInfinity(milestoneMeters)?1000:Math.Max(1,(double)milestoneMeters);
    int IntervalCount(out double length)
    {
        length=0;int count=0;
        if(repeatingIntervals!=null)foreach(float step in repeatingIntervals)
            if(!float.IsNaN(step)&&!float.IsInfinity(step)&&step>0){length+=step;count++;}
        return count;
    }
    // All callers use the same zero-based schedule, including the reel label.
    // Invalid/duplicate/out-of-order Inspector entries are ignored without sorting or allocations.
    public float MilestoneAt(int index)
    {
        index=Math.Max(0,index);float previous=0;
        if(openingMilestones!=null)
        foreach(float depth in openingMilestones)
        {
            if(float.IsNaN(depth)||float.IsInfinity(depth)||depth<=previous)continue;
            if(index--==0)return depth;previous=depth;
        }
        int intervals=IntervalCount(out double cycle);
        if(intervals>0)
        {
            double depth=previous+index/intervals*cycle;int remainder=index%intervals;
            foreach(float step in repeatingIntervals)
            {
                if(float.IsNaN(step)||float.IsInfinity(step)||step<=0)continue;
                depth+=step;if(remainder--==0)break;
            }
            return (float)Math.Min(float.MaxValue,depth);
        }
        double spacing=RegularSpacing;
        return (float)Math.Min(float.MaxValue,(Math.Floor(previous/spacing)+1+index)*spacing);
    }
    public int MilestonesReached(float depth)
    {
        if(float.IsNaN(depth)||float.IsInfinity(depth)||depth<0)return 0;
        float previous=0;int early=0;
        if(openingMilestones!=null)
        foreach(float threshold in openingMilestones)
        {
            if(float.IsNaN(threshold)||float.IsInfinity(threshold)||threshold<=previous)continue;
            previous=threshold;if(depth>=threshold)early++;
        }
        int intervals=IntervalCount(out double cycle);
        if(intervals>0)
        {
            double distance=Math.Max(0,(double)depth-previous),cycles=Math.Floor(distance/cycle);
            double remainder=distance-cycles*cycle,offset=0,additional=cycles*intervals;
            foreach(float step in repeatingIntervals)
            {
                if(float.IsNaN(step)||float.IsInfinity(step)||step<=0)continue;
                offset+=step;if(offset<=remainder)additional++;
            }
            return (int)Math.Min(int.MaxValue,early+additional);
        }
        double spacing=RegularSpacing;
        double regular=Math.Max(0,Math.Floor(depth/spacing)-Math.Floor(previous/spacing));
        return (int)Math.Min(int.MaxValue,early+regular);
    }
    public Entry Get(KatokBonusKind kind)
    {
        int n=(int)kind;
        if(entries==null||n<0||n>=entries.Length)return null;
        return entries[n];
    }
    public string Describe(KatokBonusKind kind,int rank)
    {
        var e=Get(kind);if(e==null)return "";
        string duration=e.Duration(rank).ToString("0.#",DrillLanguage.IsEnglish?System.Globalization.CultureInfo.InvariantCulture:System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
        int percent=Mathf.RoundToInt(e.Power(rank)*100);
        if(DrillLanguage.IsEnglish)
        {
            switch(kind)
            {
                case KatokBonusKind.Motor:return "Roller speed +"+percent+"% for the rest of the run.";
                case KatokBonusKind.Turbo:return "Boost: +"+percent+"% speed for "+duration+" s.";
                case KatokBonusKind.Ice:return "Rocket freezes your drill for "+duration+" s.";
                case KatokBonusKind.Slime:return "Rocket slows your drill by "+percent+"% for "+duration+" s.";
                case KatokBonusKind.Drain:return "Rocket removes "+Mathf.RoundToInt(e.Power(rank))+" moves without dealing health damage.";
                case KatokBonusKind.Heat:return "Move recovery takes "+percent+"% longer for "+duration+" s.";
                case KatokBonusKind.Damage:return "Rocket deals "+Mathf.RoundToInt(e.Power(rank))+" health damage.";
                default:return "A hit increases Roller speed by "+percent+"% for "+duration+" s.";
            }
        }
        switch(kind)
        {
            case KatokBonusKind.Motor:return "Скорость Катка +"+percent+"%. До конца забега.";
            case KatokBonusKind.Turbo:return "Форсаж: +"+percent+"% скорости на "+duration+" с.";
            case KatokBonusKind.Ice:return "Ракета замораживает машинку на "+duration+" с.";
            case KatokBonusKind.Slime:return "Ракета снижает скорость на "+percent+"% на "+duration+" с.";
            case KatokBonusKind.Drain:return "Ракета отнимает "+Mathf.RoundToInt(e.Power(rank))+" хода. Без урона здоровью.";
            case KatokBonusKind.Heat:return "Восстановление хода дольше на "+percent+"% в течение "+duration+" с.";
            case KatokBonusKind.Damage:return "Ракета наносит "+Mathf.RoundToInt(e.Power(rank))+" урон здоровью.";
            default:return "Попадание ускоряет Каток на "+percent+"% на "+duration+" с.";
        }
    }
}

/// <summary>Bounded per-run data and a separate RNG; never touches world/drop RNG or saves.</summary>
public sealed class KatokBonusRun
{
    readonly int[] ranks=new int[8];
    readonly int[] rockets=new int[8];
    int rocketLimit=5;
    readonly System.Random random;
    readonly int[] eligible=new int[8];
    bool unresolved;
    public readonly KatokBonusKind[] Result=new KatokBonusKind[3];
    public int CompletedMilestones {get;private set;}
    public int ReachedMilestones {get;private set;}
    public int ResultRank {get;private set;}
    public KatokBonusKind ResultKind {get;private set;}
    public bool ResultChanged {get;private set;}
    public int FailureStreak {get;private set;}
    public int SuccessfulSpins {get;private set;}
    public bool HasUpgradesAvailable {get {for(int i=0;i<8;i++)if(ranks[i]<2||(i>=2&&rockets[i]<rocketLimit))return true;return false;}}
    public int Pending=>Mathf.Max(0,ReachedMilestones-CompletedMilestones);
    public KatokBonusRun(int seed){random=new System.Random(seed);Result[0]=KatokBonusKind.Motor;Result[1]=KatokBonusKind.Ice;Result[2]=KatokBonusKind.Heat;}
    public int Rank(KatokBonusKind kind)=>ranks[(int)kind];
    public int RocketCount(KatokBonusKind kind)=>kind>=KatokBonusKind.Ice&&ranks[(int)kind]>0?Mathf.Clamp(rockets[(int)kind],1,rocketLimit):0;
    public int OwnedBonusCount {get {int count=0;for(int i=0;i<ranks.Length;i++)if(ranks[i]>0)count++;return count;}}
    public bool TryRemoveRandomBonus(System.Random selection,out KatokBonusKind removed)
    {
        removed=default;int count=OwnedBonusCount;if(count==0||selection==null)return false;
        int chosen=selection.Next(count);
        for(int i=0;i<ranks.Length;i++)if(ranks[i]>0&&chosen--==0)
        {removed=(KatokBonusKind)i;ranks[i]=rockets[i]=0;return true;}
        return false;
    }
    bool Eligible(int n,int rank)=>ranks[n]<rank||(n>=2&&rockets[n]<rocketLimit);
    public float NextBonusChance(KatokBonusCatalog config)=>!HasUpgradesAvailable||config==null?0:
        Mathf.Clamp01(Mathf.Clamp01(config.pairChance+config.tripleChance)+FailureStreak*Mathf.Clamp01(config.missChanceIncrease));
    public void ObserveDepth(float depth,KatokBonusCatalog config)
    {
        if(config!=null)ReachedMilestones=Mathf.Max(ReachedMilestones,config.MilestonesReached(depth));
    }
    public void Roll(KatokBonusCatalog config)
    {
        unresolved=true;
        rocketLimit=Mathf.Clamp(config.maximumRocketsPerSalvo,1,5);
        float success=NextBonusChance(config);
        float baseTotal=Mathf.Max(0,config.pairChance)+Mathf.Max(0,config.tripleChance);
        float tripleShare=baseTotal>0?Mathf.Clamp01(config.tripleChance/baseTotal):.125f;
        double chance=random.NextDouble();
        int rank=chance<success*tripleShare?2:chance<success?1:0;
        int count=0;
        if(rank>0)
        {
            // The first won upgrade is a directly slowing rocket, so the
            // announced rocket mechanic is present in every ordinary run.
            bool hasSlowingRocket=ranks[(int)KatokBonusKind.Ice]>0||ranks[(int)KatokBonusKind.Slime]>0;
            for(int i=0;i<8;i++)if(Eligible(i,rank)&&(hasSlowingRocket||i==(int)KatokBonusKind.Ice||i==(int)KatokBonusKind.Slime))eligible[count++]=i;
            // When no ordinary unlock or rocket stack remains, show a real
            // triple for an available rank upgrade; never waste a win.
            if(count==0&&rank==1){rank=2;for(int i=0;i<8;i++)if(Eligible(i,rank))eligible[count++]=i;}
            if(count==0)rank=0;
        }
        if(rank==0)
        {
            int a=random.Next(8),b=(a+1+random.Next(7))%8,c;
            do{c=random.Next(8);}while(c==a||c==b);
            Result[0]=(KatokBonusKind)a;Result[1]=(KatokBonusKind)b;Result[2]=(KatokBonusKind)c;
        }
        else
        {
            int chosen=eligible[random.Next(count)];
            Result[0]=Result[1]=(KatokBonusKind)chosen;
            Result[2]=rank==2?(KatokBonusKind)chosen:(KatokBonusKind)((chosen+1+random.Next(7))%8);
            int swap=random.Next(3);var temp=Result[2];Result[2]=Result[swap];Result[swap]=temp;
        }
        Evaluate(Result[0],Result[1],Result[2],out var kind,out int resultRank);
        ResultKind=kind;ResultRank=resultRank;ResultChanged=false;
    }
    public bool Resolve()
    {
        if(Pending<=0||!unresolved)return false;
        unresolved=false;
        CompletedMilestones++;
        ResultChanged=ResultRank>0&&Grant(ResultKind,ResultRank,ResultKind>=KatokBonusKind.Ice?RocketCount(ResultKind)+1:1);
        if(ResultChanged){FailureStreak=0;SuccessfulSpins++;}
        else if(HasUpgradesAvailable){if(FailureStreak<int.MaxValue)FailureStreak++;}
        else FailureStreak=0;
        return true;
    }
    public bool Grant(KatokBonusKind kind,int rank,int salvo=1)
    {
        int n=(int)kind;if(n<0||n>=8||rank<1)return false;
        int nextRank=Mathf.Max(ranks[n],Mathf.Clamp(rank,1,2));
        int nextRockets=n>=2?Mathf.Max(rockets[n],Mathf.Clamp(salvo,1,rocketLimit)):0;
        if(nextRank==ranks[n]&&nextRockets==rockets[n])return false;
        ranks[n]=nextRank;rockets[n]=nextRockets;return true;
    }
    public static void Evaluate(KatokBonusKind a,KatokBonusKind b,KatokBonusKind c,out KatokBonusKind kind,out int rank)
    {
        kind=a;rank=0;
        if(a==b||a==c){rank=a==b&&a==c?2:1;return;}
        if(b==c){kind=b;rank=1;}
    }
}
