using LexWatch.Api.Intake;

namespace LexWatch.Api.MailTrial;

public sealed class MailTrialService(MailTrialQuota quota,TimeProvider time,IGmailTrialGateway gmail)
{
    private static MailTrialFailure Error(int status,string code,string text)=>new(status,code,text);
    private static MailTrialRun Find(MailTrialSession s,Guid id)
    {s.RequireActive();return s.Runs.GetValueOrDefault(id)??throw Error(404,"NOT_FOUND","개인 체험을 찾을 수 없습니다.");}

    public MailTrialList List(MailTrialSession s)
    {lock(s.Sync){s.RequireActive();return new(s.Runs.Values.OrderByDescending(r=>r.CreatedAt).Select(Dto).ToArray(),s.Notices.ToArray());}}
    public MailTrialRunDto Detail(MailTrialSession s,Guid id)
    {lock(s.Sync)return Dto(Find(s,id));}

    public async Task<MailTrialRunDto> SendAsync(MailTrialSession s,Guid requestId,string scenarioId,CancellationToken ct)
    {
        var sample=IntakeSamples.Find(scenarioId)??throw Error(400,"INVALID_SCENARIO","고정 체험 메일을 선택해 주세요.");
        lock(s.Sync)
        {
            s.RequireActive();
            if(s.Runs.Values.FirstOrDefault(r=>r.RequestId==requestId) is {} existing)
            {
                if(existing.Sample.Id!=scenarioId)throw Error(409,"MAIL_TRIAL_REQUEST_CHANGED","같은 발송 요청의 시나리오를 변경할 수 없습니다.");
                return Dto(existing);
            }
        }
        if(!await s.Gate.WaitAsync(0,ct))throw Error(429,"MAIL_TRIAL_BUSY","다른 메일을 처리 중입니다. 완료 뒤 다시 시도해 주세요.");
        MailTrialRun? run=null;
        try
        {
            lock(s.Sync)
            {
                s.RequireActive();
                if(s.Runs.Count>=MailTrialOptions.MaxRuns)throw Error(429,"MAIL_TRIAL_RUN_LIMIT","이 연결의 체험 20건을 모두 사용했습니다.");
            }
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,s.Lifetime);
            var remaining=await quota.ReserveAsync(s.AccountHash,requestId,linked.Token);
            string token;
            lock(s.Sync)
            {
                s.RequireActive();token=s.Token();
                var marker=MailTrialSession.RandomValue();
                run=new(requestId,sample,MailTrialMessage.Create(s.Email,sample,Guid.NewGuid(),marker,time.GetUtcNow()),time.GetUtcNow()){Remaining=remaining};
                s.Runs.Add(run.Id,run);
            }
            // Reservation commits before the sole network send. Neither a timeout nor a restart refunds/retries it.
            try
            {
                var sent=await gmail.SendAsync(token,run.Message,linked.Token);
                lock(s.Sync){s.RequireActive();run.SentId=sent;run.MailState="Sent";}
            }
            catch(MailTrialFailure e) when(e.Status==401) {s.Close();throw;}
            catch(MailTrialFailure e)
            {lock(s.Sync){s.RequireActive();run.Error=e;run.MailState=e.Uncertain?"SendUnknown":"Failed";}}
            lock(s.Sync){s.RequireActive();return Dto(run);}
        }
        finally {s.Gate.Release();}
    }

    public async Task<MailTrialRunDto> CheckAsync(MailTrialSession s,Guid id,CancellationToken ct)
    {
        MailTrialRun run;string token;
        lock(s.Sync)
        {
            run=Find(s,id);
            if(run.MailState=="Received")return Dto(run);
            if(run.MailState is not ("Sent" or "SendUnknown"))throw Error(409,"MAIL_TRIAL_NOT_CHECKABLE","발송 또는 결과 미확인 메일만 수신 확인할 수 있습니다.");
            if(run.Checking || run.CheckedAt is {} checkedAt && time.GetUtcNow()-checkedAt<TimeSpan.FromSeconds(15))return Dto(run);
            run.Checking=true;run.CheckedAt=time.GetUtcNow();token=s.Token();
        }
        try
        {
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,s.Lifetime);
            var inbox=await gmail.FindInboxAsync(token,run.Message,run.SentId,linked.Token);
            lock(s.Sync)
            {
                s.RequireActive();run.Error=null;
                if(inbox is not null){run.MailState="Received";Apply(s,run);Event(run,run.Status==IntakeStatus.Assigned?"assigned":"received");}
                return Dto(run);
            }
        }
        catch(MailTrialFailure e) when(e.Status==401) {s.Close();throw;}
        catch(MailTrialFailure e)
        {lock(s.Sync){s.RequireActive();run.Error=e;return Dto(run);}}
        finally {lock(s.Sync)run.Checking=false;}
    }

    private void Event(MailTrialRun r,string kind,string? reason=null)
    {r.Events.Add(new(kind,reason,kind=="completed"?"lawyer":"partner",time.GetUtcNow()));r.UpdatedAt=time.GetUtcNow();}
    private void Notice(MailTrialSession s,MailTrialRun r,string kind)
    {
        if(!s.Notices.Any(n=>n.RequestId==r.Id && n.Kind==kind))s.Notices.Add(new(Guid.NewGuid(),r.Id,kind,time.GetUtcNow(),null));
    }
    private void Apply(MailTrialSession s,MailTrialRun r)
    {
        r.Check=IntakePolicy.Check(r.Input,IntakeSamples.Registry);r.Status=r.Check.Status;r.Owner=r.Check.Owner;
        Notice(s,r,r.Status==IntakeStatus.Assigned?"assigned":"review");
    }
    private static MailTrialRun Editable(MailTrialSession s,Guid id,uint version,bool completing=false)
    {
        var r=Find(s,id);
        if(r.MailState!="Received")throw Error(409,"MAIL_TRIAL_NOT_RECEIVED","수신 확인 뒤 접수를 처리할 수 있습니다.");
        if(r.Version!=version)throw Error(409,"REQUEST_CHANGED","최신 접수를 다시 열어 주세요.");
        if(completing?r.Status!=IntakeStatus.Assigned:IntakePolicy.IsFinal(r.Status))throw Error(409,"ALREADY_DECIDED","이미 결정됐거나 이 처리를 할 수 없는 접수입니다.");
        return r;
    }
    public Task<MailTrialRunDto> DecideAsync(MailTrialSession s,Guid id,uint version,string action,string reason,CancellationToken ct)
    {
        lock(s.Sync)
        {
            ct.ThrowIfCancellationRequested();var r=Editable(s,id,version);
            switch(action)
            {
                case "recheck":Apply(s,r);Event(r,"rechecked");break;
                case "clear":
                    if(r.Status==IntakeStatus.NeedsInformation || r.Check!.Findings.Any(f=>f.BlocksClear))throw Error(409,"RESTRICTION_HOLD","정보 보완이나 별도 수임 심사가 필요합니다.");
                    var expected=r.Check.Findings.Length==0?"no_hits_reviewed":"prior_history_reviewed";
                    if(reason!=expected)throw Error(400,"INVALID_REASON","검사 결과에 맞는 검토 사유가 필요합니다.");
                    r.Status=IntakeStatus.Assigned;r.Owner="intake-lawyer";Event(r,"clear",reason);Event(r,"assigned");Notice(s,r,"assigned");break;
                case "decline" when reason=="representation_restricted":r.Status=IntakeStatus.Declined;r.Owner=null;Event(r,"decline",reason);break;
                case "request_information" when reason=="requires_information":r.Status=IntakeStatus.NeedsInformation;r.Owner=null;Event(r,"request_information",reason);break;
                default:throw Error(400,"INVALID_REASON","처리와 사유가 올바르지 않습니다.");
            }
            r.Version++;return Task.FromResult(Dto(r));
        }
    }
    public Task<MailTrialRunDto> PartiesAsync(MailTrialSession s,Guid id,uint version,string? clientId,string? opponentId,string? matterId,CancellationToken ct)
    {
        lock(s.Sync)
        {
            ct.ThrowIfCancellationRequested();var r=Editable(s,id,version);var sample=r.Sample;var input=r.Input;
            static bool Allowed(string? value,string? current,string[] options)=>value==current || value is not null && options.Contains(value);
            if(!Allowed(clientId,input.ClientId,sample.ClientOptions) || !Allowed(opponentId,input.OpponentId,sample.OpponentOptions) || !Allowed(matterId,input.MatterId,sample.MatterOptions))
                throw Error(400,"INVALID_PARTIES","이 시나리오의 가상 보완 자료만 선택할 수 있습니다.");
            if(sample.ClientOptions.Length>0 && sample.IdentityEvidence?.PartyId!=clientId)throw Error(400,"IDENTITY_UNVERIFIED","가상 추가 확인 자료와 일치하는 당사자를 선택해 주세요.");
            r.Input=input with {ClientId=clientId,OpponentId=opponentId,MatterId=matterId,IdentityConfirmed=input.IdentityConfirmed || sample.IdentityEvidence is {} proof && proof.PartyId==clientId};
            Apply(s,r);Event(r,"parties_rechecked");r.Version++;return Task.FromResult(Dto(r));
        }
    }
    public Task<MailTrialRunDto> CompleteAsync(MailTrialSession s,Guid id,uint version,CancellationToken ct)
    {
        lock(s.Sync){ct.ThrowIfCancellationRequested();var r=Editable(s,id,version,true);r.Status=IntakeStatus.Completed;r.Version++;Event(r,"completed");return Task.FromResult(Dto(r));}
    }
    public Task ReadAsync(MailTrialSession s,Guid noticeId,CancellationToken ct)
    {
        lock(s.Sync)
        {
            s.RequireActive();ct.ThrowIfCancellationRequested();var index=s.Notices.FindIndex(n=>n.Id==noticeId);
            if(index<0)throw Error(404,"NOT_FOUND","개인 알림을 찾을 수 없습니다.");
            var notice=s.Notices[index];s.Notices[index]=notice with {ReadAt=notice.ReadAt??time.GetUtcNow()};return Task.CompletedTask;
        }
    }
    private static MailTrialRunDto Dto(MailTrialRun r)
    {
        IntakeDetail? intake=null;
        if(r.MailState=="Received")
        {
            var actions=new List<string>();string? clearReason=null;
            if(!IntakePolicy.IsFinal(r.Status))
            {
                actions.AddRange(["request_information","decline","recheck"]);
                if(r.Status!=IntakeStatus.NeedsInformation && !r.Check!.Findings.Any(f=>f.BlocksClear))
                {actions.Add("clear");clearReason=r.Check.Findings.Length==0?"no_hits_reviewed":"prior_history_reviewed";}
            }
            if(r.Status==IntakeStatus.Assigned)actions.Add("complete");
            intake=new(new(r.Id,r.Sample.Id,r.Input.Subject,r.Status.ToString(),r.Owner,r.Version,r.UpdatedAt),r.Input,r.Check!.Findings,r.Events.ToArray(),IntakeSamples.Registry.Parties,
                !IntakePolicy.IsFinal(r.Status)?r.Sample:null,actions.ToArray(),clearReason);
        }
        return new(r.Id,r.RequestId,r.Sample.Id,r.Sample.Title,r.MailState,r.CreatedAt,r.CheckedAt,r.Error?.Code,r.Error?.Message,r.Remaining,intake);
    }
}
