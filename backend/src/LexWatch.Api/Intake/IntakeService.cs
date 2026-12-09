using LexWatch.Api.Data;
using LexWatch.Api.Governance;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.Intake;

public class IntakeService(LexWatchDb db,TimeProvider time)
{
    private static IntakeFailure Failure(int status,string code,string message)=>new(status,code,message);
    private static bool Visible(IntakeRequest r,string role)=>role==DemoRoles.Partner || role==DemoRoles.Lawyer && r.Status is IntakeStatus.Assigned or IntakeStatus.Completed;
    private IQueryable<IntakeRequest> Scope(string role)=>db.Set<IntakeRequest>().AsNoTracking().Where(r=>role==DemoRoles.Partner || role==DemoRoles.Lawyer && (r.Status==IntakeStatus.Assigned || r.Status==IntakeStatus.Completed));
    private static IntakeSummary Summary(IntakeRequest r,string role)=>new(r.Id,role==DemoRoles.Partner?r.ScenarioId:null,IntakeJson.Read<IntakeInput>(r.InputJson).Subject,r.Status.ToString(),r.Owner,r.Version,r.UpdatedAt);
    private async Task<IntakeRegistry> RegistryLock(CancellationToken ct)
    {
        await IntakeStorage.EnsureAsync(db,false,ct);
        // SELECT must include xmin explicitly: EF's row version is a PostgreSQL system column.
        return await db.Set<IntakeRegistry>().FromSqlRaw("SELECT *, xmin FROM \"IntakeRegistries\" WHERE \"Id\" = 'demo' FOR SHARE").SingleAsync(ct);
    }
    private async Task Notice(IntakeRequest r,string audience,string kind,CancellationToken ct)
    {
        if(!await db.Set<IntakeNotice>().AnyAsync(n=>n.RequestId==r.Id && n.Audience==audience && n.Kind==kind,ct))
            db.Add(new IntakeNotice{RequestId=r.Id,Audience=audience,Kind=kind,CreatedAt=time.GetUtcNow()});
    }
    private void Event(IntakeRequest r,string kind,string role,string? reason=null)=>db.Add(new IntakeEvent
    {RequestId=r.Id,Kind=kind,ActorRole=role,ReasonCode=reason,InputJson=r.InputJson,RegistryVersion=r.CheckedRegistryVersion,At=time.GetUtcNow()});
    private async Task ApplyCheck(IntakeRequest r,IntakeRegistry registry,CancellationToken ct)
    {
        var check=IntakePolicy.Check(IntakeJson.Read<IntakeInput>(r.InputJson),IntakeJson.Read<IntakeRegistryData>(registry.DataJson));
        r.CheckJson=IntakeJson.Write(check); r.CheckedRegistryVersion=registry.Version; r.Status=check.Status; r.Owner=check.Owner; r.UpdatedAt=time.GetUtcNow();
        await Notice(r,check.Status==IntakeStatus.Assigned?DemoRoles.Lawyer:DemoRoles.Partner,check.Status==IntakeStatus.Assigned?"assigned":"review",ct);
    }
    public async Task<IntakeReceipt> Receive(string scenario,string role,CancellationToken ct)
    {
        var sample=IntakeSamples.Find(scenario)??throw Failure(404,"NOT_FOUND","샘플을 찾을 수 없습니다.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var registry=await RegistryLock(ct);
        var existing=await db.Set<IntakeRequest>().AsNoTracking().SingleOrDefaultAsync(r=>r.Provider=="sample" && r.Mailbox=="demo" && r.MessageId==scenario,ct);
        if(existing is not null) {await tx.CommitAsync(ct); return new(existing.Id,existing.Status.ToString(),false);}
        var r=new IntakeRequest{ScenarioId=scenario,MessageId=scenario,InputJson=IntakeJson.Write(sample.Input),CreatedAt=time.GetUtcNow()};
        db.Add(r); await ApplyCheck(r,registry,ct); Event(r,r.Status==IntakeStatus.Assigned?"assigned":"received",role);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(r.Id,r.Status.ToString(),true);
    }
    public async Task<IntakeList> List(string role,CancellationToken ct)
    {
        var rows=await Scope(role).OrderByDescending(r=>r.UpdatedAt).Take(100).ToArrayAsync(ct);
        var notices=await db.Set<IntakeNotice>().AsNoTracking().Where(n=>n.Audience==role).OrderByDescending(n=>n.CreatedAt)
            .Select(n=>new IntakeNoticeDto(n.Id,n.RequestId,n.Kind,n.CreatedAt,n.ReadAt)).ToArrayAsync(ct);
        return new(rows.Select(r=>Summary(r,role)).ToArray(),notices);
    }
    public async Task<IntakeDetail> Detail(Guid id,string role,CancellationToken ct)
    {
        var r=await Scope(role).SingleOrDefaultAsync(r=>r.Id==id,ct)??throw Failure(404,"NOT_FOUND","접수를 찾을 수 없습니다.");
        var partner=role==DemoRoles.Partner;
        var events=await db.Set<IntakeEvent>().AsNoTracking().Where(e=>e.RequestId==id && (partner || e.Kind=="assigned" || e.Kind=="completed"))
            .OrderBy(e=>e.At).ThenBy(e=>e.Id).Select(e=>new IntakeEventDto(e.Kind,partner?e.ReasonCode:null,e.ActorRole,e.At)).ToArrayAsync(ct);
        var check=IntakeJson.Read<IntakeCheck>(r.CheckJson);
        var actions=new List<string>(); string? clearReason=null;
        if(!IntakePolicy.IsFinal(r.Status) && partner)
        {
            actions.AddRange(["request_information","decline","recheck"]);
            if(r.Status!=IntakeStatus.NeedsInformation && !check.Findings.Any(f=>f.BlocksClear))
            { actions.Add("clear"); clearReason=check.Findings.Length==0?"no_hits_reviewed":"prior_history_reviewed"; }
        }
        if(role==DemoRoles.Lawyer && r.Status==IntakeStatus.Assigned) actions.Add("complete");
        var registry=await db.Set<IntakeRegistry>().AsNoTracking().SingleAsync(ct);
        var input=IntakeJson.Read<IntakeInput>(r.InputJson);
        var parties=IntakeJson.Read<IntakeRegistryData>(registry.DataJson).Parties;
        var visibleParties=partner?parties:parties.Where(p=>p.Id==input.ClientId || p.Id==input.OpponentId)
            .Select(p=>new IntakeParty(p.Id,p.Name,[],[])).ToArray();
        return new(Summary(r,role),input,partner?check.Findings:[],events,visibleParties,
            partner&&!IntakePolicy.IsFinal(r.Status)?IntakeSamples.Find(r.ScenarioId):null,actions.ToArray(),clearReason);
    }
    public async Task<IntakeRegistryData> Registry(CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct); var row=await RegistryLock(ct);
        var result=IntakeJson.Read<IntakeRegistryData>(row.DataJson); await tx.CommitAsync(ct); return result;
    }
    public async Task Change(Guid id,string role,uint version,string operation,IntakeParties? parties,IntakeDecision? decision,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var registry=await RegistryLock(ct);
        var r=await db.Set<IntakeRequest>().SingleOrDefaultAsync(r=>r.Id==id,ct);
        if(r is null || !Visible(r,role)) throw Failure(404,"NOT_FOUND","접수를 찾을 수 없습니다.");
        if(r.Version!=version) throw Failure(409,"REQUEST_CHANGED","다른 처리가 먼저 저장됐습니다. 최신 접수를 다시 열어 주세요.");
        if(operation=="complete")
        {
            if(r.Status!=IntakeStatus.Assigned) throw Failure(409,"ALREADY_DECIDED","배정된 접수만 완료할 수 있습니다.");
            r.Status=IntakeStatus.Completed; Event(r,"completed",role);
        }
        else
        {
            if(IntakePolicy.IsFinal(r.Status)) throw Failure(409,"ALREADY_DECIDED","이미 결정된 접수입니다.");
            if(operation=="parties")
            {
                var sample=IntakeSamples.Find(r.ScenarioId)!; var input=IntakeJson.Read<IntakeInput>(r.InputJson);
                static bool Allowed(string? value,string? current,string[] options)=>value==current || value is not null && options.Contains(value);
                if(parties is null || !Allowed(parties.ClientId,input.ClientId,sample.ClientOptions) || !Allowed(parties.OpponentId,input.OpponentId,sample.OpponentOptions) || !Allowed(parties.MatterId,input.MatterId,sample.MatterOptions))
                    throw Failure(400,"INVALID_PARTIES","이 샘플에서 확인할 수 있는 당사자만 선택해 주세요.");
                if(sample.ClientOptions.Length>0 && (sample.IdentityEvidence is null || parties.ClientId!=sample.IdentityEvidence.PartyId))
                    throw Failure(400,"IDENTITY_UNVERIFIED","추가 확인 자료와 일치하는 당사자를 선택해야 합니다.");
                r.InputJson=IntakeJson.Write(input with {ClientId=parties.ClientId,OpponentId=parties.OpponentId,MatterId=parties.MatterId,IdentityConfirmed=input.IdentityConfirmed || sample.IdentityEvidence is { } proof && proof.PartyId==parties.ClientId});
                await ApplyCheck(r,registry,ct); Event(r,"parties_rechecked",role);
            }
            else if(operation=="recheck") {await ApplyCheck(r,registry,ct); Event(r,"rechecked",role);}
            else
            {
                if(r.CheckedRegistryVersion!=registry.Version) throw Failure(409,"CHECK_STALE","관계 정보가 바뀌었습니다. 재검사한 뒤 결정해 주세요.");
                var check=IntakeJson.Read<IntakeCheck>(r.CheckJson);
                switch(decision?.Action)
                {
                    case "clear":
                        if(r.Status==IntakeStatus.NeedsInformation || check.Findings.Any(f=>f.BlocksClear)) throw Failure(409,"RESTRICTION_HOLD","정보 보완이나 별도 수임 심사가 필요합니다. 진행할 수 없습니다.");
                        var reason=check.Findings.Length==0?"no_hits_reviewed":"prior_history_reviewed";
                        if(decision.ReasonCode!=reason) throw Failure(400,"INVALID_REASON","검사 결과에 맞는 검토 사유를 선택해 주세요.");
                        r.Status=IntakeStatus.Assigned; r.Owner="intake-lawyer"; Event(r,"clear",role,reason); Event(r,"assigned",role); await Notice(r,DemoRoles.Lawyer,"assigned",ct); break;
                    case "decline" when decision.ReasonCode=="representation_restricted": r.Status=IntakeStatus.Declined; r.Owner=null; Event(r,"decline",role,decision.ReasonCode); break;
                    case "request_information" when decision.ReasonCode=="requires_information": r.Status=IntakeStatus.NeedsInformation; r.Owner=null; Event(r,"request_information",role,decision.ReasonCode); break;
                    default: throw Failure(400,"INVALID_REASON","처리 종류와 사유가 올바르지 않습니다.");
                }
            }
        }
        r.UpdatedAt=time.GetUtcNow(); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task ReadNotice(Guid id,string role,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct); await RegistryLock(ct);
        var n=await db.Set<IntakeNotice>().SingleOrDefaultAsync(n=>n.Id==id && n.Audience==role,ct)??throw Failure(404,"NOT_FOUND","알림을 찾을 수 없습니다.");
        n.ReadAt??=time.GetUtcNow(); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
