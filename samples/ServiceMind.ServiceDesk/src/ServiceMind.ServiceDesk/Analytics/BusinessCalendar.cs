using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Analytics;

internal sealed record BusinessCalendar(string Service,int Version,string TimeZone,int[] Weekdays,int StartMinute,int EndMinute,string[] Holidays,string Publisher,long PublishedAt,string Rationale)
{
    // Count actual elapsed seconds within local working shifts. Repeated DST time is elapsed working time.
    internal long Deadline(long openedAt,long workingSeconds)
    {
        var zone=TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
        var cursor=DateTimeOffset.FromUnixTimeSeconds(openedAt);
        var day=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(cursor,zone).DateTime);
        var holidays=Holidays.ToHashSet(StringComparer.Ordinal);
        for(var count=0;count<11000;count++,day=day.AddDays(1))
        {
            if(!Weekdays.Contains((int)day.DayOfWeek)||holidays.Contains(day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)))continue;
            var midnight=day.ToDateTime(TimeOnly.MinValue);
            var start=Boundary(zone,midnight.AddMinutes(StartMinute),true);
            var end=Boundary(zone,midnight.AddMinutes(EndMinute),false);
            var from=cursor>start?cursor:start;
            if(from>=end)continue;
            var available=(long)(end-from).TotalSeconds;
            if(workingSeconds<=available)return from.AddSeconds(workingSeconds).ToUnixTimeSeconds();
            workingSeconds-=available;
        }
        throw new InvalidOperationException("Calendar capacity could not cover the SLA target.");
    }

    private static DateTimeOffset Boundary(TimeZoneInfo zone,DateTime local,bool start)
    {
        // A nonexistent local boundary moves forward to the first real minute. In a repeated hour,
        // the opening is the first occurrence and the closing is the second occurrence.
        for(var count=0;zone.IsInvalidTime(local)&&count<1440;count++)local=local.AddMinutes(1);
        if(zone.IsInvalidTime(local))throw new InvalidOperationException("Calendar boundary could not be resolved.");
        var offset=zone.IsAmbiguousTime(local)?(start?zone.GetAmbiguousTimeOffsets(local).Max():zone.GetAmbiguousTimeOffsets(local).Min()):zone.GetUtcOffset(local);
        return new DateTimeOffset(local,offset).ToUniversalTime();
    }
}

public sealed class CalendarStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal CalendarStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);

    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148311)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS sla_calendar_versions (
                tenant TEXT NOT NULL, service TEXT NOT NULL, version INTEGER NOT NULL, time_zone TEXT NOT NULL,
                weekdays TEXT NOT NULL, start_minute INTEGER NOT NULL, end_minute INTEGER NOT NULL, holidays TEXT NOT NULL,
                publisher TEXT NOT NULL, published_at BIGINT NOT NULL, rationale TEXT NOT NULL,
                PRIMARY KEY(tenant,service,version));
            CREATE TABLE IF NOT EXISTS sla_policy_calendar (
                tenant TEXT NOT NULL,service TEXT NOT NULL,priority TEXT NOT NULL,policy_version INTEGER NOT NULL,calendar_version INTEGER NOT NULL,
                PRIMARY KEY(tenant,service,priority,policy_version),
                FOREIGN KEY(tenant,service,priority,policy_version) REFERENCES sla_policy_versions(tenant,service,priority,version),
                FOREIGN KEY(tenant,service,calendar_version) REFERENCES sla_calendar_versions(tenant,service,version));
            """);
    });

    private const string Columns="SELECT service,version,time_zone,weekdays,start_minute,end_minute,holidays,publisher,published_at,rationale FROM sla_calendar_versions";
    private static BusinessCalendar Row(DbDataReader r)=>new(r.GetString(0),r.GetInt32(1),r.GetString(2),JsonSerializer.Deserialize<int[]>(r.GetString(3))!,r.GetInt32(4),r.GetInt32(5),JsonSerializer.Deserialize<string[]>(r.GetString(6))!,r.GetString(7),r.GetInt64(8),r.GetString(9));
    internal static BusinessCalendar? Load(Sql.Session db,string tenant,string service,int version)=>db.Query(Columns+" WHERE tenant=$p0 AND service=$p1 AND version=$p2",Row,tenant,service,version).SingleOrDefault();
    private static List<BusinessCalendar> History(Sql.Session db,string tenant,string service)=>db.Query(Columns+" WHERE tenant=$p0 AND service=$p1 ORDER BY version DESC LIMIT 100",Row,tenant,service);

    internal DemoReply Read(DemoActor actor,string? service)=>IsService(service)&&CanAccess(actor,service!)?sql.Read(db=>DemoReply.Ok(History(db,actor.Tenant,service!))):Denied();
    internal DemoReply Publish(DemoActor actor,PublishCalendar command)
    {
        if(!actor.IsSlaManager||!IsService(command.Service)||!CanAccess(actor,command.Service!))return Denied();
        if(command.ExpectedVersion<0||!Text(command.TimeZone,100)||!Text(command.Rationale)||command.Weekdays is not {Length:>=1 and <=7}||
            command.Weekdays.Distinct().Count()!=command.Weekdays.Length||command.Weekdays.Any(d=>d is <0 or >6)||
            command.StartMinute is <0 or >=1440||command.EndMinute is <60 or >1440||command.EndMinute-command.StartMinute<60||
            (command.EndMinute-command.StartMinute)*command.Weekdays.Length<240||command.Holidays is null||command.Holidays.Length>366||
            command.Holidays.Distinct(StringComparer.Ordinal).Count()!=command.Holidays.Length||command.Holidays.Any(h=>!DateOnly.TryParseExact(h,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)))
            return Invalid("Supply a time zone, unique working weekdays, at least four working hours per week, and up to 366 ISO holiday dates.");
        if(!TimeZoneInfo.TryConvertIanaIdToWindowsId(command.TimeZone!,out _))return Invalid("Choose an installed IANA time zone, such as Australia/Sydney.");
        try{TimeZoneInfo.FindSystemTimeZoneById(command.TimeZone!);}catch(Exception e)when(e is TimeZoneNotFoundException or InvalidTimeZoneException){return Invalid("Choose an installed IANA time zone, such as Australia/Sydney.");}
        return sql.Write(db=>
        {
            var current=History(db,actor.Tenant,command.Service!).FirstOrDefault()?.Version??0;
            if(current!=command.ExpectedVersion)return Conflict();
            var calendar=new BusinessCalendar(command.Service!,current+1,command.TimeZone!,command.Weekdays.Order().ToArray(),command.StartMinute,command.EndMinute,
                command.Holidays.Order(StringComparer.Ordinal).ToArray(),actor.UserId!,clock.GetUtcNow().ToUnixTimeSeconds(),command.Rationale!.Trim());
            db.Execute("INSERT INTO sla_calendar_versions VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10)",actor.Tenant,calendar.Service,calendar.Version,
                calendar.TimeZone,JsonSerializer.Serialize(calendar.Weekdays),calendar.StartMinute,calendar.EndMinute,JsonSerializer.Serialize(calendar.Holidays),calendar.Publisher,calendar.PublishedAt,calendar.Rationale);
            return DemoReply.Created(calendar);
        });
    }

    internal DemoReply Preview(DemoActor actor,PreviewCalendar query)
    {
        if(!IsService(query.Service)||!CanAccess(actor,query.Service!))return Denied();
        if(query.Version<1||query.OpenedAt is <946684800 or >4102444800||query.WorkingSeconds is <1 or >2592000)return Invalid("Supply a calendar version, opening timestamp and bounded working duration.");
        return sql.Read(db=>Load(db,actor.Tenant,query.Service!,query.Version) is { } calendar?DemoReply.Ok(new {deadline=calendar.Deadline(query.OpenedAt,query.WorkingSeconds),calendar.TimeZone,calendar.Version}):Hidden());
    }
}
