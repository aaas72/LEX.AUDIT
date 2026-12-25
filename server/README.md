# LEX.AUDIT Backend

The LEX.AUDIT backend is an ASP.NET Core Web API implementing the core legal document analysis engine using Clean Architecture.

## Architecture

- **Domain Layer**: Contains core entities (`AuditReport`, `AuditFinding`, `Contract`), Enums (`RiskLevel`, `UserRole`), and core business abstractions.
- **Application Layer**: Contains the orchestration logic (`AuditOrchestrator`) and the audit pipeline, plus interfaces (`IPdfExtractor`, `IGeminiProvider`, `IAuditProgressNotifier`).
- **Infrastructure Layer**: Implements cross-cutting concerns:
  - `PdfExtractorService` (Using UglyToad.PdfPig for text extraction)
  - `GeminiProvider` (Integration with Google AI Studio Gemini 2.5 Pro via REST)
  - `AppDbContext` (EF Core SQLite Database)
- **Api Layer**: Exposes endpoints (`ContractsController`, `UserController`) and real-time hubs (`AuditHub` using SignalR). Registers all dependencies.

## Prerequisites

- .NET 10.0 SDK
- SQLite (built-in EF Core provider)

## Setup & Run

1. Navigate to `src/LexAudit.Api`.
2. Configure the Gemini API Key in `appsettings.json` (or via user secrets):
   ```json
   "Gemini": {
     "ApiKey": "YOUR_GEMINI_API_KEY"
   }
   ```
3. Run the migrations (if not already applied):
   ```bash
   dotnet ef database update
   ```
4. Run the API:
   ```bash
   dotnet run
   ```
5. Navigate to `https://localhost:<port>/swagger` to view the API documentation.

## Audit Pipeline

The model reads, the rules judge, and the contract text proves it. Any step that fails, fails the audit.

1. **PdfExtractorService**: rebuilds lines from letter positions, including Arabic and two-column pages.
2. **ClauseSegmenter**: splits the lines into clauses by numbering and spacing.
3. **ContractReader** (model): checks that the file is a contract, finds its type and conflicting clauses.
4. **ClauseReader** (model): reports facts from a fixed list for every clause. Skipped clauses are read again.
5. **EvidenceChecker**: looks up every quote and number in the contract. What it cannot find is marked for review.
6. **PlaybookAuditor**: sets the risk level with the rules in `Audit/Rules/playbook.json` and adds missing subjects.
7. **FindingReviewer** (model): argues against each high finding. Findings that do not hold up are marked for review.
8. **AdviceWriter**, **RiskScorer** and **SummaryWriter**: write alternatives (model), the score, and the summary (model).

To change the policy, edit `playbook.json` and raise its version. Every report stores the version and the model it used.

## Measuring Accuracy

`src/LexAudit.Eval` runs 48 labeled clauses in Arabic, English and Turkish through the real model and prints the risks found, the false alarms and every miss:

```bash
GEMINI_API_KEY=... dotnet run --project src/LexAudit.Eval
```

A lawyer has not reviewed the labels or the playbook yet.

## Real-Time Updates

Clients can connect to the `/hubs/audit` SignalR endpoint.
Join a group using `JoinContractGroup(contractId)`. Listen for the `ReceiveProgress` and `ReceiveError` events to get live updates on the pipeline stages.
