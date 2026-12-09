import { proxyMailTrial } from "@/lib/mailTrialProxy";

type Context = { params: Promise<{ segments: string[] }> };
async function handle(request: Request, context: Context) {
  const { segments } = await context.params;
  return proxyMailTrial(request, segments, {
    origin: process.env.MAIL_TRIAL_ORIGIN ?? "https://lexwatch-web.netlify.app",
    gatewayKey: process.env.MAIL_TRIAL_GATEWAY_KEY ?? "",
    upstream: process.env.NODE_ENV === "development" && process.env.MAIL_TRIAL_ORIGIN?.startsWith("http://localhost:")
      ? "http://localhost:5080" : "https://lexwatch-api-qinh.onrender.com",
  });
}
export const GET = handle;
export const POST = handle;
