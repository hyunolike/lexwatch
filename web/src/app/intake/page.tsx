"use client";
import { useRole } from "@/components/RoleSwitch";
import { WakeGate } from "@/components/WakeGate";
import { IntakeWorkspace } from "@/components/intake/IntakeWorkspace";
import { PageHeader } from "@/components/ds/layout";
import { Callout } from "@/components/ds/Callout";
import { apiFetch } from "@/lib/api";
import type { IntakeList } from "@/lib/intake";

export default function IntakePage() {
  const role = useRole();
  return <div className="space-y-6">
    <PageHeader title="업무지원" />
    <Callout tone="info" title="샘플 메일로 접수 과정을 살펴보세요">
      모든 고객과 메일은 가상 자료입니다. 실제 메일함 연결과 외부 회신은 제공하지 않습니다. 역할을 바꿔 심사와 담당자 알림을 확인할 수 있습니다.
    </Callout>
    <WakeGate<IntakeList> key={role} label="업무지원" load={() => apiFetch("/api/intake")}>
      {({status,data}) => status === 200 ? <IntakeWorkspace role={role} initial={data} /> : <Callout tone="danger">접수 목록을 불러오지 못했습니다.</Callout>}
    </WakeGate>
  </div>;
}
