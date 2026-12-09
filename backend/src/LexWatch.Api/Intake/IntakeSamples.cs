namespace LexWatch.Api.Intake;

/// <summary>고정 가상 자료. 외부 계정이나 자유 형식 고객 정보를 받지 않는다.</summary>
public static class IntakeSamples
{
    public static IntakeRegistryData Registry => new(
        [
            new("hanbit", "한빛전자", ["client@hanbit.example"], ["한빛전자 주식회사"]),
            new("serim", "세림전자", ["ceo@serim.example"], []),
            new("counsel", "세림전자 대리인", ["legal@counsel.example"], []),
            new("garam", "가람바이오", ["contact@garam.example"], []),
            new("nuri", "누리캐피탈", ["contact@nuri.example"], []),
            new("neulbom", "늘봄상사", ["request@neulbom.example"], []),
            new("saebit", "새빛유통", ["contact@saebit.example"], []),
            new("kim-1", "김민수", ["kim@one.example"], []),
            new("kim-2", "김민수", ["kim@two.example"], []),
        ],
        [new("labor-1", "한빛전자·세림전자 계약 분쟁", "labor-lawyer", true), new("old-1", "가람바이오 과거 자문", "intake-lawyer", false)],
        [
            new("labor-1", "hanbit", IntakePartyRole.Client),
            new("labor-1", "serim", IntakePartyRole.Opponent),
            new("labor-1", "counsel", IntakePartyRole.OpposingCounsel),
            new("old-1", "garam", IntakePartyRole.Client),
        ],
        [new("consult-1", "nuri", "누리캐피탈 상담 이력. 구체적 경위와 관련성을 심사해야 하는 가상 사례입니다.")]);

    private static IntakeSample New(string id, string title, string client, string opponent, string body, string? matter = null) => new(
        id, title, new(Registry.Parties.Single(p => p.Id == client).Emails[0], $"{Registry.Parties.Single(p=>p.Id==opponent).Name} 관련 검토 의뢰", body, IntakeKind.NewRequest, client, opponent, matter), [], [], []);

    public static IReadOnlyList<IntakeSample> All =>
    [
        new("client-update", "기존 고객의 진행 문의", new("client@hanbit.example", "계약 분쟁 진행 문의", "기존 계약 분쟁의 진행 상황을 확인하고 싶습니다.\n가상 메일입니다.", IntakeKind.ExistingCorrespondence, "hanbit", "serim", "labor-1"), [], [], []),
        new("adverse-documents", "상대방 대리인의 서류 전달", new("legal@counsel.example", "기존 사건 자료 전달", "세림전자 대리인으로서 해당 사건 자료를 전달드립니다.\n신규 수임 요청이 아닌 가상 업무 연락입니다.", IntakeKind.ExistingCorrespondence, "hanbit", "serim", "labor-1"), [], [], []),
        New("new-clear", "충돌 후보 없는 신규 의뢰", "neulbom", "saebit", "새빛유통과의 거래 검토를 의뢰합니다. 확인할 의뢰인은 늘봄상사입니다.\n가상 메일이며 수임 승낙이 아닙니다."),
        New("same-matter-opponent", "같은 사건 반대편의 수임 요청", "serim", "hanbit", "현재 계약 분쟁에서 한빛전자를 상대로 대리를 의뢰합니다.\n이미 한빛전자를 대리하는 관계를 확인하는 가상 사례입니다.", "labor-1"),
        New("other-matter-opponent", "진행 사건 상대방의 다른 의뢰", "serim", "saebit", "기존 계약 분쟁과 다른 거래 건을 새로 의뢰합니다.\n현재 상대방 관계를 먼저 심사해야 하는 가상 사례입니다."),
        New("former-client", "과거 고객이 관련된 의뢰", "neulbom", "garam", "가람바이오와의 거래 건을 의뢰합니다. 의뢰인은 늘봄상사입니다.\n가상 메일입니다."),
        New("past-consultation", "기존 상담 당사자가 관련된 의뢰", "neulbom", "nuri", "누리캐피탈과의 거래 건을 의뢰합니다. 의뢰인은 늘봄상사입니다.\n가상 메일입니다."),
        new("ambiguous-name", "동명이인과 새 주소 확인", new("kim@new.example", "김민수 신규 문의", "김민수입니다. 새빛유통과의 거래를 문의합니다.\n가상 메일입니다.", IntakeKind.NewRequest, null, "saebit", ClaimedName: "김민수"), ["kim-1", "kim-2"], [], [],new("kim-1","가상 추가 확인 자료: 기존 확인 주소 kim@one.example에서 새 주소 kim@new.example 사용을 확인했습니다. kim@two.example의 동명이인과 구분합니다.")),
        new("missing-opponent", "상대방 정보 보완", new("request@neulbom.example", "거래 검토 의뢰", "거래 검토를 의뢰합니다. 상대방 확인이 아직 필요합니다.\n가상 보완 자료에서 새빛유통을 확인할 수 있습니다.", IntakeKind.NewRequest, "neulbom", null), [], ["saebit"], []),
    ];

    public static IntakeSample? Find(string id) => All.SingleOrDefault(s => s.Id == id);
}
