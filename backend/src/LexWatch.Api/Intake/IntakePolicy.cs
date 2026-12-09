namespace LexWatch.Api.Intake;

/// <summary>관계 기록을 조회하는 보수적 접수 규칙. 법률적 수임 승낙이나 외부 회신은 하지 않는다.</summary>
public static class IntakePolicy
{
    public static bool IsFinal(IntakeStatus status) => status is IntakeStatus.Assigned or IntakeStatus.Declined or IntakeStatus.Completed;
    private static IntakeCheck Need(string code, string message) => new(IntakeStatus.NeedsInformation, [new(code, message)]);
    private static bool Address(IntakeParty p, string sender) => p.Emails.Any(e => string.Equals(e.Trim(), sender.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IntakeCheck Check(IntakeInput input, IntakeRegistryData registry)
    {
        if (input.Kind == IntakeKind.ExistingCorrespondence)
        {
            var matter = registry.Matters.SingleOrDefault(m => m.Id == input.MatterId && m.IsOpen);
            var senderIds = registry.Parties.Where(p => Address(p, input.Sender)).Select(p => p.Id).ToHashSet();
            if (matter is null || !registry.Relationships.Any(r => r.MatterId == matter.Id && senderIds.Contains(r.PartyId)))
                return Need("EXISTING_CASE_UNVERIFIED", "기존 사건과 발신자의 참여 관계를 확인해야 합니다.");
            return new(IntakeStatus.Assigned, [], matter.Owner);
        }
        if (input.Kind != IntakeKind.NewRequest)
            return Need("INTAKE_KIND_UNCLEAR", "신규 의뢰인지 기존 사건 연락인지 확인해야 합니다.");

        var client = registry.Parties.SingleOrDefault(p => p.Id == input.ClientId);
        var opponent = registry.Parties.SingleOrDefault(p => p.Id == input.OpponentId);
        if (client is null || (!input.IdentityConfirmed && !Address(client, input.Sender)))
            return Need("SENDER_UNVERIFIED", "이름이나 도메인만으로 동일인을 확정하지 않습니다. 의뢰인을 확인해 주세요.");
        if (opponent is null)
            return Need("OPPONENT_REQUIRED", "상대방 정보가 필요합니다. 정보 보완 뒤 다시 검사합니다.");
        if (client.Id == opponent.Id)
            return Need("PARTY_RELATION_UNCLEAR", "의뢰인과 상대방의 관계를 다시 확인해야 합니다.");

        var findings = new List<IntakeFinding>();
        foreach (var matter in registry.Matters)
        {
            bool Has(string id, IntakePartyRole role) => registry.Relationships.Any(r => r.MatterId == matter.Id && r.PartyId == id && r.Role == role);
            if (matter.IsOpen)
            {
                if (input.MatterId == matter.Id && Has(client.Id, IntakePartyRole.Opponent) && Has(opponent.Id, IntakePartyRole.Client))
                    findings.Add(new("SAME_MATTER_OPPOSING", "같은 사건에서 반대편을 대리하는 수임 관계가 있습니다. 일반 진행으로 해제할 수 없습니다.", client.Id, matter.Id, true));
                else
                {
                    if (Has(client.Id, IntakePartyRole.Opponent))
                        findings.Add(new("CURRENT_ADVERSE_OTHER", "의뢰인이 현재 진행 사건의 상대방입니다. 별도 수임 심사가 필요합니다.", client.Id, matter.Id, true));
                    if (Has(opponent.Id, IntakePartyRole.Client))
                        findings.Add(new("CURRENT_CLIENT_ADVERSE", "새 의뢰의 상대방을 현재 대리하고 있습니다. 별도 수임 심사가 필요합니다.", opponent.Id, matter.Id, true));
                }
            }
            else
                foreach(var relation in registry.Relationships.Where(r=>r.MatterId==matter.Id && (r.PartyId==client.Id || r.PartyId==opponent.Id)))
                    findings.Add(new("FORMER_RELATIONSHIP", "과거 사건 참여 관계의 관련성과 비밀정보 경위를 확인해야 합니다. 자동 수임 불가 판정은 아닙니다.", relation.PartyId, matter.Id, false, matter.Title,
                        $"확인한 당사자 ID와 과거 사건의 {relation.Role switch {IntakePartyRole.Client=>"의뢰인",IntakePartyRole.Opponent=>"상대방",_=>"상대방 대리인"}} 관계 일치"));
        }
        foreach (var consultation in registry.Consultations.Where(c => c.PartyId == client.Id || c.PartyId == opponent.Id))
            findings.Add(new("PRIOR_CONSULTATION", "상담 이력이 있습니다. 상담의 경위와 관련성을 심사해야 합니다.", consultation.PartyId,RecordTitle:$"{consultation.Id}: {consultation.Summary}",MatchBasis:"확인한 당사자 ID와 상담 당사자 일치"));

        findings=findings.Select(f=>f.RecordTitle is null && f.MatterId is not null
            ? f with {RecordTitle=registry.Matters.Single(m=>m.Id==f.MatterId).Title,MatchBasis="확인한 당사자 ID와 현재 사건 참여 역할 일치"}:f).ToList();

        return findings.Count == 0
            ? new(IntakeStatus.NeedsReview, [])
            : new(IntakeStatus.ConflictHold, findings.ToArray());
    }
}
