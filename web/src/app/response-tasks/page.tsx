"use client";
import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { useRole } from "@/components/RoleSwitch";
import { WakeGate } from "@/components/WakeGate";
import { PageHeader } from "@/components/ds/layout";
import { Callout } from "@/components/ds/Callout";
import { ResponseTaskWorkspace } from "@/components/response-tasks/ResponseTaskWorkspace";
import { taskFetch, taskQuery, type TaskList } from "@/lib/responseTasks";

export default function ResponseTasksPage() {
  return <Suspense fallback={<p>대응 업무 화면을 준비하고 있습니다.</p>}><Tasks /></Suspense>;
}
function Tasks() {
  const role = useRole();
  const params = useSearchParams();
  const reviewId = params.get("reviewId");
  const create = params.get("create") === "1";
  return <div className="space-y-5"><PageHeader title="대응 업무" /><WakeGate<TaskList> key={`${role}:${reviewId}:${create}`} label="대응 업무" load={() => taskFetch(role, taskQuery({ reviewId }))}>
    {({ status, data }) => status === 200 ? <ResponseTaskWorkspace key={`${role}:${reviewId}:${create}`} role={role} reviewId={reviewId} create={create} initial={data} /> : <Callout tone="danger">업무 목록을 불러오지 못했습니다. 검토 링크와 역할을 확인해 주세요.</Callout>}
  </WakeGate></div>;
}
