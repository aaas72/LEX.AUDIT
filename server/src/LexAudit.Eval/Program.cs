// Measures the audit on labeled clauses with the real model.
// Usage: GEMINI_API_KEY=... dotnet run --project src/LexAudit.Eval
// Optional: GEMINI_URL to test another model, and a path to another labeled file as the first argument.

using System.Text.Json;
using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Infrastructure.Services;
using Microsoft.Extensions.Configuration;

// A network proxy can add the real key, so a missing variable is not an error
var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "added-by-proxy";
var config = new ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:BaseUrl"] = Environment.GetEnvironmentVariable("GEMINI_URL") })
    .Build();
using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
var provider = new GeminiProvider(http, config);
var model = new ModelClient(provider, apiKey);
var playbook = Playbook.Default;

var path = args.FirstOrDefault() ?? Path.Combine(AppContext.BaseDirectory, "clauses.json");
var samples = JsonSerializer.Deserialize<List<Sample>>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

var findings = new Dictionary<string, List<AuditFinding>>();
foreach (var group in samples.GroupBy(s => (s.Language, s.Role)))
{
    var clauses = group.Select((s, i) => new Clause($"C{i + 1:D3}", 1, s.Text)).ToList();
    var role = Enum.Parse<UserRole>(group.Key.Role);
    var reading = await new ClauseReader(playbook.Facts.ToList()).ReadAsync(model, clauses, role, "Services", CancellationToken.None);
    var found = new PlaybookAuditor(playbook)
        .Audit(clauses, reading, new ContractOverview { IsContract = true }, role, group.Key.Language)
        .Where(f => f.RuleCode != PlaybookAuditor.MissingTopicCode)
        .ToList();
    await new FindingReviewer(playbook).ReviewAsync(model, found, clauses, role, CancellationToken.None);

    foreach (var (sample, clause) in group.Zip(clauses))
    {
        findings[sample.Id] = found.Where(f => f.ClauseId == clause.Id).ToList();
    }
}

Console.WriteLine($"Model {provider.Model}, playbook {playbook.Version}, {samples.Count} clauses");
Console.WriteLine($"{"",-10}{"risks found",14}{"right rule",14}{"false alarms",14}{"unconfirmed",14}");
foreach (var (name, group) in samples.GroupBy(s => s.Language).Select(g => (g.Key, g.ToList())).Append(("all", samples)))
{
    var risky = group.Where(s => s.Expected.Count > 0).ToList();
    var safe = group.Where(s => s.Expected.Count == 0).ToList();
    var all = group.SelectMany(s => findings[s.Id]).ToList();
    Console.WriteLine(
        $"{name,-10}" +
        $"{$"{risky.Count(s => findings[s.Id].Count > 0)}/{risky.Count}",14}" +
        $"{$"{risky.Count(HasExpectedRule)}/{risky.Count}",14}" +
        $"{$"{safe.Count(s => findings[s.Id].Count > 0)}/{safe.Count}",14}" +
        $"{$"{all.Count(f => f.NeedsReview)}/{all.Count}",14}");
}

foreach (var sample in samples.Where(s => s.Expected.Count > 0 ? !HasExpectedRule(s) : findings[s.Id].Count > 0))
{
    var got = string.Join(", ", findings[sample.Id].Select(f => $"{f.RuleCode} ({f.RiskLevel})"));
    Console.WriteLine($"\n{sample.Id}: expected [{string.Join(", ", sample.Expected)}], got [{got}]\n  {sample.Text}");
}

bool HasExpectedRule(Sample s) => findings[s.Id].Any(f => s.Expected.Contains(f.RuleCode));

/// <param name="Expected">Playbook rules that fit the clause; one of them is enough. Empty for a clause without risk.</param>
internal record Sample(string Id, string Language, string Role, List<string> Expected, string Text);
