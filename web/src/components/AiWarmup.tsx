"use client";
import { useEffect } from "react";
import { usePathname } from "next/navigation";
import { aiWaker } from "@/lib/aiWaker";

/** 앱을 열면 잠든 AI 서비스를 바로 깨운다(chat-wake CW-01). 검토 화면에 갈 때쯤 깨어 있게 한다. 아무것도 그리지 않는다. */
export function AiWarmup() {
  const pathname = usePathname();
  useEffect(() => {
    // The offline comparison page does not need to wake any backend service.
    if (pathname !== "/search-lab") void aiWaker.warm();
  }, [pathname]);
  return null;
}
