using System.Net;
using LexAudit.Application.Audit;
using LexAudit.Infrastructure.Services;
using Microsoft.Extensions.Configuration;

namespace LexAudit.Tests;

[TestFixture]
public class GeminiTests
{
    [TestCase("ar-EG,ar;q=0.9", "ar")]
    [TestCase("tr", "tr")]
    [TestCase("de-DE", "en")]
    [TestCase("", "en")]
    public void Language_IsNormalized(string header, string expected) =>
        Assert.That(AuditLanguage.Normalize(header), Is.EqualTo(expected));

    [Test]
    public void ModelJson_ReadsFencedJson() =>
        Assert.That(ModelJson.Parse<List<int>>("```json\n[1, 2]\n```"), Is.EqualTo(new[] { 1, 2 }));

    [Test]
    public async Task Key_IsSentInAHeaderAndNeverInTheAddress()
    {
        var handler = new Handler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"candidates":[{"content":{"parts":[{"text":"{}"}]},"finishReason":"STOP"}]}""")
        });

        var answer = await Provider(handler).GenerateJsonAsync("s", "u", JsonSchema.Object(("a", JsonSchema.Text)), "secret", CancellationToken.None);

        Assert.That(answer, Is.EqualTo("{}"));
        Assert.That(handler.Request!.Headers.GetValues("x-goog-api-key"), Is.EqualTo(new[] { "secret" }));
        Assert.That(handler.Request.RequestUri!.ToString(), Does.Not.Contain("key="));
        Assert.That(handler.Body, Does.Contain("""
            "responseJsonSchema":{"type":"object","properties":{"a":{"type":"string"}},"required":["a"]}
            """.Trim()));
    }

    [Test]
    public void CutOffAnswer_IsAnError()
    {
        var handler = new Handler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"candidates":[{"content":{"parts":[{"text":"{"}]},"finishReason":"MAX_TOKENS"}]}""")
        });

        Assert.ThrowsAsync<InvalidOperationException>(() => Provider(handler).GenerateJsonAsync("s", "u", JsonSchema.Text, "k", CancellationToken.None));
    }

    private static GeminiProvider Provider(Handler handler) =>
        new(new HttpClient(handler), new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:BaseUrl"] = "https://gemini.test/models/m1:generateContent?key=" })
            .Build());

    private class Handler(HttpResponseMessage response) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = await request.Content!.ReadAsStringAsync(ct);
            return response;
        }
    }
}
