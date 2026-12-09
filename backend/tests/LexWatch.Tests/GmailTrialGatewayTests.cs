using System.Net;
using System.Text;
using System.Text.Json;
using LexWatch.Api.Intake;
using LexWatch.Api.MailTrial;

namespace LexWatch.Tests;

public class GmailTrialGatewayTests
{
    private static MailTrialMessage Message() => MailTrialMessage.Create("self@example.com",IntakeSamples.Find("new-clear")!,Guid.NewGuid(),"fixed-secret-marker",DateTimeOffset.UtcNow);
    private static HttpResponseMessage Json(object value,HttpStatusCode status=HttpStatusCode.OK)=>new(status){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")};
    private static object Metadata(MailTrialMessage message,string[] labels,string marker="fixed-secret-marker",string to="self@example.com")=>new
    {
        id="inbox-id",labelIds=labels,payload=new{headers=new[]{
            new{name="Message-ID",value=message.MessageId},new{name="From",value="Self <self@example.com>"},
            new{name="To",value=to},new{name="X-LexWatch-Trial",value=marker},
        }},
    };

    [Fact]
    public async Task Send_is_self_addressed_fixed_mime_and_never_retries()
    {
        var message=Message();int calls=0;
        using var client=new HttpClient(new AsyncMailHandler(async req=>
        {
            calls++;Assert.Equal("https://gmail.googleapis.com/gmail/v1/users/me/messages/send",req.RequestUri!.ToString());
            Assert.Equal("Bearer",req.Headers.Authorization!.Scheme);Assert.Equal("token-a",req.Headers.Authorization.Parameter);
            var data=JsonDocument.Parse(await req.Content!.ReadAsStringAsync()).RootElement.GetProperty("raw").GetString()!;
            var raw=Encoding.UTF8.GetString(Convert.FromBase64String(data.Replace('-','+').Replace('_','/').PadRight((data.Length+3)/4*4,'=')));
            Assert.Contains("To: self@example.com\r\n",raw);Assert.Contains("From: self@example.com\r\n",raw);
            Assert.DoesNotContain("Bcc:",raw);Assert.DoesNotContain("Cc:",raw);
            Assert.Contains("X-LexWatch-Trial: fixed-secret-marker",raw);Assert.Contains(message.MessageId,raw);
            Assert.Contains("Content-Transfer-Encoding: base64",raw);
            return Json(new{id="sent-id"});
        }));
        Assert.Equal("sent-id",await new GmailTrialGateway(client).SendAsync("token-a",message,default));
        Assert.Equal(1,calls);Assert.Null(client.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public async Task Known_sent_id_without_inbox_uses_exact_message_id_lookup_and_verifies_received_copy()
    {
        var message=Message();var paths=new List<string>();
        using var client=new HttpClient(new AsyncMailHandler(req=>
        {
            var uri=req.RequestUri!;paths.Add(uri.PathAndQuery);
            Assert.Equal("token",req.Headers.Authorization!.Parameter);
            if(uri.AbsolutePath.EndsWith("/sent-id"))return Task.FromResult(Json(Metadata(message,["SENT"])));
            if(uri.AbsolutePath.EndsWith("/messages"))
            {
                var query=Uri.UnescapeDataString(uri.Query);
                Assert.Contains("rfc822msgid:",query);Assert.Contains(message.MessageId.Trim('<','>'),query);
                Assert.Contains("labelIds=INBOX",query);Assert.Contains("maxResults=10",query);
                return Task.FromResult(Json(new{messages=new[]{new{id="inbox-id"}}}));
            }
            Assert.EndsWith("/inbox-id",uri.AbsolutePath);
            Assert.Contains("format=metadata",uri.Query);
            return Task.FromResult(Json(Metadata(message,["INBOX","SENT"])));
        }));
        Assert.Equal("inbox-id",await new GmailTrialGateway(client).FindInboxAsync("token",message,"sent-id",default));
        Assert.Equal(3,paths.Count);
    }

    [Theory]
    [InlineData("wrong-marker","self@example.com",true)]
    [InlineData("fixed-secret-marker","other@example.com",true)]
    [InlineData("fixed-secret-marker","self@example.com",false)]
    public async Task A_marker_destination_or_inbox_mismatch_never_becomes_receipt(string marker,string to,bool inbox)
    {
        var message=Message();
        using var client=new HttpClient(new AsyncMailHandler(req=>Task.FromResult(req.RequestUri!.AbsolutePath.EndsWith("/messages")
            ?Json(new{messages=Array.Empty<object>()}):Json(Metadata(message,inbox?["INBOX"]:["SENT"],marker,to)))));
        Assert.Null(await new GmailTrialGateway(client).FindInboxAsync("token",message,"sent-id",default));
    }

    [Theory]
    [InlineData(401,"GMAIL_RECONNECT_REQUIRED",false)]
    [InlineData(403,"GMAIL_ACCESS_DENIED",false)]
    [InlineData(429,"GMAIL_RATE_LIMIT",false)]
    [InlineData(400,"GMAIL_SEND_REJECTED",false)]
    [InlineData(500,"GMAIL_SEND_UNKNOWN",true)]
    public async Task Provider_failure_is_safe_and_not_retried(int status,string code,bool uncertain)
    {
        int calls=0;
        using var client=new HttpClient(new AsyncMailHandler(_=>{calls++;return Task.FromResult(Json(new{error="private-google-detail"},(HttpStatusCode)status));}));
        var error=await Assert.ThrowsAsync<MailTrialFailure>(()=>new GmailTrialGateway(client).SendAsync("private-token",Message(),default));
        Assert.Equal(code,error.Code);Assert.Equal(uncertain,error.Uncertain);Assert.Equal(1,calls);
        Assert.DoesNotContain("private-",error.Message);
    }

    [Fact]
    public async Task Timeout_has_unknown_outcome_and_no_automatic_resend()
    {
        int calls=0;using var client=new HttpClient(new AsyncMailHandler(_=>{calls++;throw new TaskCanceledException();}));
        var error=await Assert.ThrowsAsync<MailTrialFailure>(()=>new GmailTrialGateway(client).SendAsync("token",Message(),default));
        Assert.True(error.Uncertain);Assert.Equal(1,calls);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"id\":42}")]
    [InlineData("{\"id\":\"invalid/id\"}")]
    public async Task Malformed_success_has_safe_unknown_outcome(string body)
    {
        using var client=new HttpClient(new AsyncMailHandler(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)})));
        var error=await Assert.ThrowsAsync<MailTrialFailure>(()=>new GmailTrialGateway(client).SendAsync("token",Message(),default));
        Assert.True(error.Uncertain);Assert.Equal("GMAIL_SEND_UNKNOWN",error.Code);
    }

    [Fact]
    public void A_header_injection_address_is_rejected_before_building_a_message()
    {
        Assert.Throws<MailTrialFailure>(()=>MailTrialMessage.Create("self@example.com\r\nBcc:other@example.com",IntakeSamples.Find("new-clear")!,Guid.NewGuid(),"marker",DateTimeOffset.UtcNow));
    }
}

internal sealed class AsyncMailHandler(Func<HttpRequestMessage,Task<HttpResponseMessage>> fn):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)=>fn(request);
}
