using static ServiceMind.ServiceDesk.Analytics.AnalyticsScope;
using static ServiceMind.ServiceDesk.Analytics.AnalyticsStore;

namespace ServiceMind.ServiceDesk.Analytics;

public sealed class PredictiveStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal PredictiveStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);

    internal DemoReply Read(DemoActor actor,ReadPredictiveInsights query)
    {
        var scope=Create(actor,query.Scope,query.Service,query.Days,clock.GetUtcNow().ToUnixTimeSeconds());
        if(scope is null||scope.Name=="mine")return DemoReply.Reject(403,"Predictive insights require a permitted specialist queue or enterprise analytics role.");
        return sql.Read(db=>
        {
            var cutoff=scope.AsOf-7*86400L;
            var trainingSince=cutoff-90*86400L;
            var training=db.Query(Cohort+"""
                , sampled AS (
                    SELECT service,original_priority,opened_at,verified_at,
                        ROW_NUMBER() OVER (PARTITION BY service,original_priority ORDER BY opened_at DESC,id) AS n
                    FROM cohort WHERE forecast_eligible=1 AND opened_at<$p8 AND (verified_at IS NULL OR verified_at>=opened_at)
                ) SELECT service,original_priority,COALESCE(verified_at,$p8)-opened_at,CASE WHEN verified_at IS NULL THEN 0 ELSE 1 END
                FROM sampled WHERE n<=2000 ORDER BY service,original_priority,n
                """,r=>new TrainingRow(r.GetString(0),r.GetString(1),new(r.GetInt64(2),Count(r,3)==1)),scope.Parameters(trainingSince,cutoff));
            var models=training.GroupBy(t=>(t.Service,t.Priority)).ToDictionary(g=>g.Key,g=>new RecoveryRiskModel(g.Select(t=>t.Observation)));
            var args=scope.Parameters(scope.Since,scope.AsOf);
            var total=Convert.ToInt64(db.Scalar(Cohort+" SELECT COUNT(*) FROM cohort WHERE verified_at IS NULL",args));
            var candidates=db.Query(Cohort+"""
                 SELECT id,service,original_priority,opened_at,resolution_due,forecast_eligible FROM cohort WHERE verified_at IS NULL
                 ORDER BY resolution_due,opened_at,id LIMIT 1000
                """,r=>new PredictionCandidate(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt64(3),r.GetInt64(4),r.GetInt32(5)==1),args);
            var predictions=candidates.Select(c=>Predict(c,models,scope.AsOf,cutoff)).ToArray();
            var groups=predictions.GroupBy(p=>(p.Service,p.Priority)).OrderBy(g=>g.Key.Service).ThenBy(g=>g.Key.Priority).Select(g=>new
            {
                service=g.Key.Service,priority=g.Key.Priority,examined=g.Count(),scored=g.Count(p=>p.Probability is not null),
                high=g.Count(p=>p.Band=="high"),moderate=g.Count(p=>p.Band=="moderate"),low=g.Count(p=>p.Band=="low"),
                overdue=g.Count(p=>p.Band=="overdue"),abstained=g.Count(p=>p.Band=="insufficient-evidence"),
                historicalSamples=models.GetValueOrDefault(g.Key)?.Samples??0
            }).ToArray();
            // The optional record-level watchlist is only returned for the caller's assigned queues.
            var watchlist=scope.Enterprise?Array.Empty<RiskPrediction>():predictions.Where(p=>p.Band is "overdue" or "high" or "moderate")
                .OrderByDescending(p=>p.Band=="overdue").ThenByDescending(p=>p.Probability).ThenBy(p=>p.ResolutionDue).Take(30).ToArray();
            var evaluation=Evaluate(db,scope,models,cutoff);
            return DemoReply.Ok(new {scope=scope.Name,asOf=scope.AsOf,trainingSince,trainingCutoff=cutoff,model="Kaplan-Meier conditional recovery survival",
                totalActive=total,examined=predictions.Length,scored=predictions.Count(p=>p.Probability is not null),
                overdue=predictions.Count(p=>p.Band=="overdue"),high=predictions.Count(p=>p.Band=="high"),
                abstained=predictions.Count(p=>p.Band=="insufficient-evidence"),groups,watchlist,evaluation,
                explanation="Estimates use observed elapsed-time employee recovery durations and right-censored unresolved cases. Calendar-bound and monitoring-origin incidents abstain until separately calibrated; observed deadline breaches remain visible."});
        });
    }

    private static RiskPrediction Predict(PredictionCandidate candidate,Dictionary<(string,string),RecoveryRiskModel> models,long now,long cutoff)
    {
        var age=now-candidate.OpenedAt;
        var deadline=candidate.ResolutionDue-candidate.OpenedAt;
        var model=models.GetValueOrDefault((candidate.Service,candidate.Priority));
        var overdue=candidate.ResolutionDue<now;
        var probability=overdue||candidate.OpenedAt<cutoff||!candidate.Eligible?null:model?.Predict(age,deadline);
        var band=overdue?"overdue":probability switch { >=0.65=>"high",>=0.35=>"moderate",not null=>"low",_=>"insufficient-evidence" };
        return new(candidate.Id,candidate.Service,candidate.Priority,candidate.ResolutionDue,probability is null?null:Math.Round(probability.Value,4),band,
            candidate.Eligible?model?.AtRisk(age)??0:0,overdue?"Resolution deadline has passed.":!candidate.Eligible?"Calendar-bound or monitoring-origin cohort requires separate calibration.":candidate.OpenedAt<cutoff?"Opened before the prediction cohort.":probability is null?
            "Too few comparable cases remain at risk, or follow-up does not cover this deadline.":"Conditional estimate from comparable historical cases.");
    }

    private static object Evaluate(Sql.Session db,AnalyticsScope scope,Dictionary<(string,string),RecoveryRiskModel> models,long cutoff)
    {
        // Matured deadlines only. Train as of the cutoff; never use outcomes observed after it during fitting.
        var rows=db.Query(Cohort+"""
                 SELECT service,original_priority,resolution_due-opened_at,
                    CASE WHEN verified_at IS NULL OR verified_at>resolution_due THEN 1 ELSE 0 END,forecast_eligible
                 FROM cohort WHERE resolution_due<$p8 AND resolution_due>opened_at
                 ORDER BY opened_at,id LIMIT 2000
                """,r=>new EvaluationRow(r.GetString(0),r.GetString(1),r.GetInt64(2),Count(r,3)==1,r.GetInt32(4)==1),scope.Parameters(cutoff,scope.AsOf));
        var estimates=rows.Select(row=>new {actual=row.Breached?1.0:0.0,probability=row.Eligible?models.GetValueOrDefault((row.Service,row.Priority))?.Predict(0,row.Budget):null})
            .Where(row=>row.probability is not null).ToArray();
        return new {maturedSample=rows.Count,evaluated=estimates.Length,abstained=rows.Count-estimates.Length,
            brierScore=estimates.Length>=20?Math.Round(estimates.Average(row=>Math.Pow(row.probability!.Value-row.actual,2)),4):(double?)null,
            observedBreachRate=estimates.Length>=20?Math.Round(estimates.Average(row=>row.actual),4):(double?)null,
            description="Time-split holdout, scored from intake. At least twenty evaluated cases are required to report quality."};
    }

    private sealed record TrainingRow(string Service,string Priority,RecoveryObservation Observation);
    private sealed record PredictionCandidate(string Id,string Service,string Priority,long OpenedAt,long ResolutionDue,bool Eligible);
    private sealed record EvaluationRow(string Service,string Priority,long Budget,bool Breached,bool Eligible);
    private sealed record RiskPrediction(string Id,string Service,string Priority,long ResolutionDue,double? Probability,string Band,int AtRisk,string Explanation);
}
