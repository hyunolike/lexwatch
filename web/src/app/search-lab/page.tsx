import type { Metadata } from "next";
import data from "@/data/retrieval-lab.json";
import type { LabData } from "@/lib/retrievalLab";
import { SearchLab } from "./SearchLab";

export const metadata: Metadata = { title: "검색 비교 | LexWatch", description: "녹화 법령과 36개 평가 질문으로 검색 방식과 한국어 토큰화를 비교합니다." };

export default function SearchLabPage() {
  return <SearchLab data={data as LabData} />;
}
