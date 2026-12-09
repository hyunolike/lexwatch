"use client";
import { Suspense } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useRole } from "@/components/RoleSwitch";
import { WakeGate } from "@/components/WakeGate";
import { IntakeWorkspace } from "@/components/intake/IntakeWorkspace";
import { PageHeader } from "@/components/ds/layout";
import { Callout } from "@/components/ds/Callout";
import { intakeFetch, type IntakeList } from "@/lib/intake";
import { MailTrialWorkspace } from "@/components/mail-trial/MailTrialWorkspace";

export default function IntakePage() {
  return <Suspense fallback={<p className="text-ui text-ink-muted">업무지원 화면을 준비하고 있습니다.</p>}><IntakeModes /></Suspense>;
}
function IntakeModes() {
  const role = useRole();
  const params = useSearchParams();
  const real = params.get("mode") === "real";
  return <div className="space-y-6">
    <PageHeader title="업무지원" />
    <nav aria-label="업무지원 체험 방식" className="flex flex-wrap gap-2">
      {[{href:"/intake",label:"가상 메일 체험",active:!real},{href:"/intake?mode=real",label:"실제 Gmail 체험",active:real}].map(mode=><Link key={mode.href} href={mode.href} aria-current={mode.active?"page":undefined} className={`rounded-md border px-4 py-2 text-label ${mode.active?"border-brand bg-brand text-on-brand":"border-line-strong bg-surface text-ink"}`}>{mode.label}</Link>)}
    </nav>
    {real ? <MailTrialWorkspace authError={params.has("mail_error")} /> : <>
    <Callout tone="info" title="샘플 메일로 접수 과정을 살펴보세요">
      모든 고객과 메일은 가상 자료입니다. 역할을 바꿔 심사와 담당자 알림을 확인할 수 있습니다. 본인 주소로 시험 메일을 보내려면 실제 Gmail 체험을 선택해 주세요.
    </Callout>
    <WakeGate<IntakeList> key={role} label="업무지원" load={() => intakeFetch(role,"")}>
      {({status,data}) => status === 200 ? <IntakeWorkspace role={role} initial={data} /> : <Callout tone="danger">접수 목록을 불러오지 못했습니다.</Callout>}
    </WakeGate>
    </>}
  </div>;
}
