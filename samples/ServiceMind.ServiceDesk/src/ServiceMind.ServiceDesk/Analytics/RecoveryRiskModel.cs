namespace ServiceMind.ServiceDesk.Analytics;

internal sealed record RecoveryObservation(long Duration,bool Verified);

/// <summary>Kaplan-Meier estimate of time until requester-confirmed recovery.</summary>
internal sealed class RecoveryRiskModel
{
    private readonly SurvivalPoint[] points;
    private readonly long[] durations;
    internal const int MinimumAtRisk=20;
    internal const int MinimumEvents=5;

    internal RecoveryRiskModel(IEnumerable<RecoveryObservation> observations)
    {
        var ordered=observations.OrderBy(o=>o.Duration).ToArray();
        durations=ordered.Select(o=>o.Duration).ToArray();
        Events=ordered.Count(o=>o.Verified);
        var survival=1.0;
        var atRisk=ordered.Length;
        var values=new List<SurvivalPoint>();
        foreach(var group in ordered.GroupBy(o=>o.Duration))
        {
            var events=group.Count(o=>o.Verified);
            if(events>0)survival*=1.0-(double)events/atRisk;
            values.Add(new(group.Key,survival));
            atRisk-=group.Count();
        }
        points=values.ToArray();
    }

    internal int Samples=>durations.Length;
    internal int Events { get; }
    internal int AtRisk(long age)=>durations.Length-UpperBound(durations,age);

    // P(T > deadline | T > age). Censored observations never count as verified recoveries.
    internal double? Predict(long age,long deadline)
    {
        if(age<0 || deadline<=age || Events<MinimumEvents || AtRisk(age)<MinimumAtRisk)return null;
        var baseline=Survival(age);
        if(baseline<=0 || (deadline>durations[^1] && points[^1].Survival>0))return null;
        return Math.Clamp(Survival(deadline)/baseline,0,1);
    }

    private double Survival(long time)
    {
        int low=0,high=points.Length;
        while(low<high)
        {
            var middle=low+(high-low)/2;
            if(points[middle].Duration<=time)low=middle+1;else high=middle;
        }
        return low==0?1:points[low-1].Survival;
    }

    private static int UpperBound(long[] values,long time)
    {
        int low=0,high=values.Length;
        while(low<high)
        {
            var middle=low+(high-low)/2;
            if(values[middle]<=time)low=middle+1;else high=middle;
        }
        return low;
    }

    private sealed record SurvivalPoint(long Duration,double Survival);
}
