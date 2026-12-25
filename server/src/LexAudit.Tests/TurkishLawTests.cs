using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Law;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Enums;
using static LexAudit.Domain.Enums.PartyRelation;

namespace LexAudit.Tests;

/// <summary>Every rule of the Turkish library, with a contract that it fits and one that it does not.</summary>
[TestFixture]
public class TurkishLawTests
{
    private const string Clause = "The clause in question.";

    // A contract to try a rule on. The fact is null for a rule about the contract as a whole.
    public record Case(
        string Type, PartyRelation Relation, string? Fact = null, double? Value = null, string Unit = "none",
        Harm Harms = Harm.User, UserRole Role = UserRole.Client, bool Unlimited = false, string Language = "tr", ClauseCategory Topic = ClauseCategory.Unknown);

    private static readonly Dictionary<string, (Case Hit, Case Miss)> Cases = new()
    {
        ["TR-CONS-CHANGE"] = (new("Services", Consumer, "UNILATERAL_PRICE_CHANGE"), new("Services", Consumer, "UNILATERAL_PRICE_CHANGE", Harms: Harm.Other)),
        ["TR-CONS-UNFAIR"] = (new("Services", Consumer, "RIGHTS_WAIVER", Harms: Harm.Other, Role: UserRole.ServiceProvider), new("Services", Business, "RIGHTS_WAIVER")),
        ["TR-CONS-COURT"] = (new("Sale", Consumer, "COURT_CHOICE"), new("Sale", Business, "COURT_CHOICE")),
        ["TR-CONS-DEFECT"] = (new("Sale", Consumer, "DEFECT_PERIOD", 6, "months"), new("Sale", Consumer, "DEFECT_PERIOD", 24, "months")),
        ["TR-CONS-WITHDRAWAL"] = (new("Sale", Consumer, "NO_WITHDRAWAL"), new("Sale", Business, "NO_WITHDRAWAL")),
        ["TR-CONS-LAW"] = (new("Sale", Consumer, "FOREIGN_LAW"), new("Sale", Business, "FOREIGN_LAW")),

        ["TR-EMP-LIABILITY"] = (new("Employment", Employment, "LIABILITY_LIMITED"), new("Services", Business, "LIABILITY_LIMITED")),
        ["TR-EMP-NONCOMPETE-LONG"] = (new("Employment", Employment, "NON_COMPETE", 3, "years"), new("Employment", Employment, "NON_COMPETE", 2, "years")),
        ["TR-EMP-NONCOMPETE"] = (new("Employment", Employment, "NON_COMPETE", 12, "months"), new("Services", Business, "NON_COMPETE", 12, "months")),
        ["TR-EMP-PENALTY"] = (new("Employment", Employment, "EMPLOYEE_PENALTY"), new("Employment", Employment, "PENALTY")),
        ["TR-EMP-RELEASE"] = (new("Employment", Employment, "EMPLOYEE_RELEASE"), new("Services", Business, "EMPLOYEE_RELEASE")),
        ["TR-EMP-PROBATION"] = (new("Employment", Employment, "PROBATION", 6, "months"), new("Employment", Employment, "PROBATION", 60, "days")),
        ["TR-EMP-NOTICE"] = (new("Employment", Employment, "EMPLOYMENT_NOTICE", 2, "weeks"), new("Employment", Employment, "EMPLOYMENT_NOTICE", 2, "months")),
        ["TR-EMP-HOURS"] = (new("Employment", Employment, "WORKING_HOURS", 48, "hours"), new("Employment", Employment, "WORKING_HOURS", 45, "hours")),
        ["TR-EMP-OVERTIME"] = (new("Employment", Employment, "OVERTIME_UNPAID"), new("Services", Business, "OVERTIME_UNPAID")),
        ["TR-EMP-LEAVE"] = (new("Employment", Employment, "ANNUAL_LEAVE", 10, "days"), new("Employment", Employment, "ANNUAL_LEAVE", 14, "days")),
        ["TR-EMP-LEAVE-WAIVED"] = (new("Employment", Employment, "LEAVE_WAIVED"), new("Employment", Employment, "ANNUAL_LEAVE", 20, "days")),
        ["TR-EMP-WAGE-PERIOD"] = (new("Employment", Employment, "WAGE_PERIOD", 60, "days"), new("Employment", Employment, "WAGE_PERIOD", 31, "days")),
        ["TR-EMP-SETOFF"] = (new("Employment", Employment, "WAGE_SET_OFF"), new("Employment", Employment, "WAGE_FINE")),
        ["TR-EMP-FINE"] = (new("Employment", Employment, "WAGE_FINE"), new("Employment", Employment, "WAGE_SET_OFF")),
        ["TR-EMP-REINSTATE"] = (new("Employment", Employment, "DISMISSAL_PROTECTION_WAIVED"), new("Services", Business, "DISMISSAL_PROTECTION_WAIVED")),
        ["TR-EMP-CHANGE"] = (new("Employment", Employment, "UNILATERAL_CHANGE"), new("Services", Business, "UNILATERAL_CHANGE")),
        ["TR-EDU-STAFF"] = (new("Employment", Employment, "PRIVATE_SCHOOL_STAFF_TERM", 9, "months"), new("Employment", Employment, "PRIVATE_SCHOOL_STAFF_TERM", 12, "months")),
        ["TR-EMP-FIXED"] = (new("Employment", Employment, "FIXED_TERM_EMPLOYMENT"), new("Services", Business, "FIXED_TERM_EMPLOYMENT")),
        ["TR-EMP-COURT"] = (new("Employment", Employment, "COURT_CHOICE"), new("Services", Business, "COURT_CHOICE")),
        ["TR-EMP-LAW"] = (new("Employment", Employment, "FOREIGN_LAW"), new("Services", Business, "FOREIGN_LAW")),
        ["TR-EMP-CURRENCY"] = (new("Employment", Employment, "FOREIGN_CURRENCY"), new("Services", Business, "FOREIGN_CURRENCY")),
        ["TR-EMP-IP"] = (new("Employment", Employment, "BROAD_IP_ASSIGNMENT"), new("Software", Business, "BROAD_IP_ASSIGNMENT")),

        ["TR-RE-FORM"] = (new("RealEstateSale", Private), new("Sale", Private)),
        ["TR-RE-PROMISE"] = (new("Construction", Private, "REAL_ESTATE_TRANSFER_PROMISE"), new("RealEstateSale", Private, "REAL_ESTATE_TRANSFER_PROMISE")),
        ["TR-RE-FOREIGN"] = (new("RealEstateSale", Private, "FOREIGN_BUYER"), new("RealEstateSale", Private)),
        ["TR-RE-CURRENCY"] = (new("RealEstateSale", Private, "FOREIGN_CURRENCY"), new("Sale", Private, "FOREIGN_CURRENCY")),
        ["TR-LEASE-CURRENCY"] = (new("Lease", Business, "FOREIGN_CURRENCY"), new("RealEstateSale", Business, "FOREIGN_CURRENCY")),
        ["TR-LEASE-INCREASE"] = (new("Lease", Private, "RENT_INCREASE"), new("Services", Business, "RENT_INCREASE")),
        ["TR-LEASE-DEPOSIT"] = (new("Lease", Private, "RENT_DEPOSIT", 6, "months"), new("Lease", Private, "RENT_DEPOSIT", 3, "months")),
        ["TR-LEASE-PENALTY"] = (new("Lease", Private, "TENANT_PENALTY"), new("Lease", Private, "PENALTY")),
        ["TR-LEASE-TERM"] = (new("Lease", Private, "LANDLORD_ENDS_AT_TERM"), new("Services", Business, "LANDLORD_ENDS_AT_TERM")),
        ["TR-LEASE-EVICTION"] = (new("Lease", Private, "EVICTION_UNDERTAKING"), new("Services", Business, "EVICTION_UNDERTAKING")),

        ["TR-SALE-DEFECT"] = (new("Sale", Business, "NO_WARRANTY"), new("Services", Business, "NO_WARRANTY")),
        ["TR-SALE-TITLE"] = (new("Sale", Business, "TITLE_RETENTION"), new("Sale", Business)),
        ["TR-TRADE-NONCOMPETE"] = (new("Distribution", Business, "NON_COMPETE", 1, "years"), new("Services", Business, "NON_COMPETE", 1, "years")),
        ["TR-TRADE-NOTICE"] = (new("Distribution", Business, "AGENCY_NOTICE", 30, "days"), new("Distribution", Business, "AGENCY_NOTICE", 3, "months")),
        ["TR-TRADE-GOODWILL"] = (new("Distribution", Business, "GOODWILL_COMPENSATION_WAIVED"), new("Services", Business, "GOODWILL_COMPENSATION_WAIVED")),
        ["TR-TRADE-PRICE"] = (new("Distribution", Business, "RESALE_PRICE_FIXED"), new("Distribution", Business)),
        ["TR-COM-PAYMENT"] = (new("Supply", Business, "LATE_PAYMENT_TERM", 90, "days"), new("Supply", Business, "LATE_PAYMENT_TERM", 60, "days")),
        ["TR-COM-INTEREST"] = (new("Supply", Business, "LATE_INTEREST_WAIVED"), new("Supply", Private, "LATE_INTEREST_WAIVED")),
        ["TR-COM-COMPOUND"] = (new("Loan", Private, "COMPOUND_INTEREST"), new("Loan", Private)),
        ["TR-COM-NOTICE"] = (new("Services", Business, "INFORMAL_NOTICE"), new("Services", Private, "INFORMAL_NOTICE")),
        ["TR-COM-PENALTY"] = (new("Services", Business, "PENALTY"), new("Services", Private, "PENALTY")),
        ["TR-SERV-REVOKE"] = (new("Services", Business, "LOCK_IN", 2, "years"), new("Supply", Business, "LOCK_IN", 2, "years")),
        ["TR-SERV-CURRENCY"] = (new("Services", Business, "FOREIGN_CURRENCY"), new("Supply", Business, "FOREIGN_CURRENCY")),

        ["TR-INV-SHARES"] = (new("Investment", Business, "SHARE_TRANSFER"), new("Investment", Business)),
        ["TR-INV-PROFIT"] = (new("Partnership", Private, "PROFIT_WITHOUT_LOSS"), new("Services", Business, "PROFIT_WITHOUT_LOSS")),
        ["TR-INV-ARBITRATION"] = (new("Investment", Business, "ARBITRATION"), new("Services", Business, "ARBITRATION")),
        ["TR-ENERGY-LICENSE"] = (new("Energy", Business, "ELECTRICITY_ACTIVITY"), new("Services", Business, "ELECTRICITY_ACTIVITY")),
        ["TR-ENERGY-TARIFF"] = (new("Energy", Business, "ELECTRICITY_PRICE"), new("Supply", Business, "ELECTRICITY_PRICE")),
        ["TR-EDU-REFUND"] = (new("Education", Consumer, "SCHOOL_FEE_NOT_REFUNDED"), new("Services", Consumer, "SCHOOL_FEE_NOT_REFUNDED")),

        ["TR-GEN-GROSS"] = (new("Services", Consumer, "GROSS_FAULT_EXCLUDED"), new("Employment", Employment, "GROSS_FAULT_EXCLUDED")),
        // A term that favors the user is no safer in court, so the harmed side does not matter
        ["TR-GEN-LIABILITY"] = (new("Services", Business, "LIABILITY_LIMITED", Harms: Harm.Other), new("Employment", Employment, "LIABILITY_LIMITED")),
        ["TR-GEN-CHANGE"] = (new("Services", Business, "UNILATERAL_CHANGE"), new("Employment", Employment, "UNILATERAL_CHANGE")),
        ["TR-GEN-PENALTY"] = (new("Services", Private, "PENALTY"), new("Services", Business, "PENALTY")),
        ["TR-GEN-LIMITATION"] = (new("Services", Business, "LIMITATION_CHANGED"), new("Services", Business)),
        ["TR-GEN-COURT"] = (new("Loan", Private, "COURT_CHOICE"), new("Loan", Business, "COURT_CHOICE")),
        ["TR-GEN-LAW"] = (new("Services", Business, "FOREIGN_LAW"), new("Services", Consumer, "FOREIGN_LAW")),
        ["TR-GEN-FOREIGN-COURT"] = (new("Services", Business, "FOREIGN_COURT"), new("Services", Business, "COURT_CHOICE")),
        ["TR-GEN-GUARANTEE"] = (new("Loan", Business, "PERSONAL_GUARANTEE"), new("Loan", Business)),
        ["TR-GEN-FUTURE-WORKS"] = (new("Software", Business, "FUTURE_WORKS_TRANSFER"), new("Software", Business, "COPYRIGHT_TRANSFER")),
        ["TR-GEN-COPYRIGHT"] = (new("Software", Business, "COPYRIGHT_TRANSFER"), new("Software", Business, "FUTURE_WORKS_TRANSFER")),
        ["TR-GEN-DATA"] = (new("Services", Business, "DATA_MISUSE"), new("Services", Business, "DATA_ABROAD")),
        ["TR-GEN-DATA-ABROAD"] = (new("Services", Business, "DATA_ABROAD"), new("Services", Business, "DATA_MISUSE")),
        ["TR-GEN-LANGUAGE"] = (new("Services", Business, Language: "en"), new("Services", Business, Language: "tr")),

        ["TR-CONS-DELIVERY"] = (new("Sale", Consumer, "DELIVERY_PERIOD", 45, "days"), new("Sale", Consumer, "DELIVERY_PERIOD", 1, "months")),
        ["TR-CONS-SUBSCRIPTION"] = (new("Services", Consumer, "AUTO_RENEWAL"), new("Services", Business, "AUTO_RENEWAL")),
        ["TR-CONS-NOTE"] = (new("Sale", Consumer, "PROMISSORY_NOTE"), new("Sale", Business, "PROMISSORY_NOTE")),
        ["TR-CONS-COMPOUND"] = (new("Loan", Consumer, "COMPOUND_INTEREST"), new("Loan", Private, "COMPOUND_INTEREST")),
        ["TR-CONS-GUARANTEE"] = (new("Loan", Consumer, "PERSONAL_GUARANTEE"), new("Loan", Business, "PERSONAL_GUARANTEE")),
        ["TR-CONS-EARLY-LOAN"] = (new("Loan", Consumer, "EARLY_PAYMENT_FEE"), new("Loan", Business, "EARLY_PAYMENT_FEE")),
        ["TR-CONS-ACCELERATION-LOAN"] = (new("Loan", Consumer, "DEBT_ACCELERATION"), new("Sale", Consumer, "DEBT_ACCELERATION")),
        ["TR-CONS-ACCELERATION"] = (new("Sale", Consumer, "DEBT_ACCELERATION"), new("Loan", Consumer, "DEBT_ACCELERATION")),
        ["TR-CONS-TYING"] = (new("Services", Consumer, "TIED_PURCHASE"), new("Services", Business, "TIED_PURCHASE")),
        ["TR-CONS-OFFPLAN"] = (new("RealEstateSale", Consumer, "OFF_PLAN_HOME"), new("RealEstateSale", Private, "OFF_PLAN_HOME")),
        ["TR-CONS-INSTALMENTS"] = (new("Sale", Consumer, "INSTALMENT_SALE"), new("Sale", Business, "INSTALMENT_SALE")),

        ["TR-EMP-SEVERANCE"] = (new("Employment", Employment, "SEVERANCE_WAIVED"), new("Services", Business, "SEVERANCE_WAIVED")),
        ["TR-EMP-REMOTE"] = (new("Employment", Employment, "REMOTE_WORK"), new("Services", Business, "REMOTE_WORK")),
        ["TR-EMP-DISMISSAL"] = (new("Employment", Employment, "DISMISSAL_WITHOUT_REASON"), new("Services", Business, "DISMISSAL_WITHOUT_REASON")),
        ["TR-EMP-HOLIDAY"] = (new("Employment", Employment, "HOLIDAY_WORK_UNPAID"), new("Services", Business, "HOLIDAY_WORK_UNPAID")),
        ["TR-EMP-REST"] = (new("Employment", Employment, "NO_WEEKLY_REST"), new("Services", Business, "NO_WEEKLY_REST")),
        ["TR-EMP-EQUAL"] = (new("Employment", Employment, "UNEQUAL_TREATMENT"), new("Services", Business, "UNEQUAL_TREATMENT")),
        ["TR-EMP-INVENTION"] = (new("Employment", Employment, "EMPLOYEE_INVENTION"), new("Services", Business, "EMPLOYEE_INVENTION")),
        ["TR-EMP-NIGHT"] = (new("Employment", Employment, "NIGHT_HOURS", 9, "hours"), new("Employment", Employment, "NIGHT_HOURS", 7.5, "hours")),
        ["TR-WORK-JOINT"] = (new("Services", Business, "SUBCONTRACTED_WORKERS"), new("Services", Private, "SUBCONTRACTED_WORKERS")),

        ["TR-LEASE-CHANGE"] = (new("Lease", Private, "UNILATERAL_CHANGE"), new("Services", Private, "UNILATERAL_CHANGE")),
        ["TR-LEASE-REPAIRS"] = (new("Lease", Private, "TENANT_BEARS_REPAIRS"), new("Services", Business, "TENANT_BEARS_REPAIRS")),
        ["TR-LEASE-SUBLET"] = (new("Lease", Private, "SUBLETTING"), new("Services", Business, "SUBLETTING")),
        ["TR-LEASE-EXIT"] = (new("Lease", Private, "LANDLORD_EXTRA_EXIT"), new("Services", Business, "LANDLORD_EXTRA_EXIT")),
        ["TR-LEASE-TOURISM"] = (new("Lease", Private, "SHORT_HOME_RENTAL"), new("Services", Business, "SHORT_HOME_RENTAL")),
        ["TR-RE-BROKER-FEE"] = (new("Services", Private, "BROKER_SALE_FEE", 5, "percent"), new("Services", Private, "BROKER_SALE_FEE", 4, "percent")),
        ["TR-RE-BROKER-RENT"] = (new("Services", Private, "BROKER_RENT_FEE", 2, "months"), new("Services", Private, "BROKER_RENT_FEE", 1, "months")),
        ["TR-RE-BROKER"] = (new("Services", Private, "PROPERTY_BROKERAGE"), new("Services", Private)),
        ["TR-RE-SPOUSE"] = (new("RealEstateSale", Private), new("RealEstateSale", Business)),

        ["TR-LOAN-ASSET"] = (new("Loan", Business, "LENDER_TAKES_ASSET"), new("Loan", Business)),
        ["TR-LOAN-CURRENCY"] = (new("Loan", Private, "FOREIGN_CURRENCY"), new("Supply", Business, "FOREIGN_CURRENCY")),
        ["TR-TRADE-NONCOMPETE-LONG"] = (new("Distribution", Business, "NON_COMPETE", 6, "years"), new("Distribution", Business, "NON_COMPETE", 5, "years")),
        ["TR-TRADE-TERRITORY"] = (new("Distribution", Business, "TERRITORY_RESTRICTION"), new("Distribution", Private, "TERRITORY_RESTRICTION")),
        ["TR-TRADE-COMMISSION"] = (new("Distribution", Business, "COMMISSION_PERIOD", 6, "months"), new("Distribution", Business, "COMMISSION_PERIOD", 90, "days")),
        ["TR-TRADE-CARRIER"] = (new("Services", Business, "CARRIER_LIABILITY_LIMITED"), new("Services", Business, "LIABILITY_LIMITED")),
        ["TR-SALE-INSTALMENTS"] = (new("Sale", Private, "INSTALMENT_SALE"), new("Sale", Consumer, "INSTALMENT_SALE")),
        ["TR-SALE-RISK"] = (new("Sale", Business, "RISK_BEFORE_DELIVERY"), new("Sale", Consumer, "RISK_BEFORE_DELIVERY")),
        ["TR-SALE-CURRENCY"] = (new("Supply", Business, "FOREIGN_CURRENCY"), new("Services", Business, "FOREIGN_CURRENCY")),
        ["TR-COM-INVOICE"] = (new("Supply", Business, "INVOICE_ACCEPTANCE"), new("Supply", Private, "INVOICE_ACCEPTANCE")),
        ["TR-COM-RATE"] = (new("Loan", Business, "INTEREST_RATE"), new("Loan", Private, "INTEREST_RATE")),

        ["TR-GEN-RATE"] = (new("Loan", Private, "INTEREST_RATE"), new("Loan", Business, "INTEREST_RATE")),
        ["TR-GEN-EVIDENCE"] = (new("Services", Business, "EVIDENCE_AGREEMENT"), new("Services", Business)),
        ["TR-GEN-HELPERS"] = (new("Services", Business, "HELPERS_LIABILITY_EXCLUDED"), new("Employment", Employment, "HELPERS_LIABILITY_EXCLUDED")),
        ["TR-GEN-TERMS"] = (new("Services", Business, "HIDDEN_TERMS"), new("Services", Business)),
        ["TR-GEN-OTHER-GUARANTEE"] = (new("Loan", Business, "OTHER_GUARANTEE"), new("Loan", Business, "PERSONAL_GUARANTEE")),
        ["TR-GEN-ARBITRATION-LAND"] = (new("RealEstateSale", Private, "ARBITRATION"), new("Services", Business, "ARBITRATION")),
        ["TR-GEN-ARBITRATION"] = (new("Services", Business, "ARBITRATION"), new("Services", Consumer, "ARBITRATION")),
        ["TR-GEN-TRADEMARK"] = (new("Distribution", Business, "INDUSTRIAL_RIGHT_TRANSFER"), new("Software", Business, "COPYRIGHT_TRANSFER")),
        ["TR-GEN-DATA-PROCESSOR"] = (new("Software", Business, "DATA_PROCESSING"), new("Software", Business, "DATA_MISUSE")),
        ["TR-WORK-FIXED"] = (new("Construction", Business, "FIXED_PRICE_WORK"), new("Services", Business, "FIXED_PRICE_WORK")),

        ["TR-GAP-MEDIATION-WORK"] = (new("Employment", Employment), new("Employment", Employment, Topic: ClauseCategory.DisputeResolution)),
        ["TR-GAP-MEDIATION-TRADE"] = (new("Services", Business), new("Services", Business, Topic: ClauseCategory.DisputeResolution)),
        ["TR-GAP-MEDIATION-CONS"] = (new("Services", Consumer), new("Services", Private)),
        ["TR-GAP-LOAN"] = (new("Loan", Private), new("Loan", Private, Topic: ClauseCategory.PaymentTerms)),
        ["TR-GAP-WORK-DEFECTS"] = (new("Construction", Private), new("Services", Private)),

        ["TR-GAP-NOTICE"] = (new("Employment", Employment), new("Employment", Employment, Topic: ClauseCategory.Termination)),
        ["TR-GAP-PAYMENT"] = (new("Services", Business), new("Services", Business, Topic: ClauseCategory.PaymentTerms)),
        ["TR-GAP-DEFECTS"] = (new("Supply", Business), new("Supply", Private)),
        ["TR-GAP-WORK-EXIT"] = (new("Construction", Private), new("Services", Private)),
        ["TR-GAP-HARDSHIP"] = (new("Lease", Private), new("Lease", Private, Topic: ClauseCategory.ForceMajeure))
    };

    [Test]
    public void EveryRule_HasACase() =>
        Assert.That(Cases.Keys, Is.EquivalentTo(LawLibrary.Turkey.Rules.Select(r => r.Code)));

    [TestCaseSource(nameof(Codes))]
    public void Rule_AppliesOnlyWhereItShould(string code)
    {
        var (hit, miss) = Cases[code];

        Assert.That(Audit(hit).Select(f => f.Code), Does.Contain(code));
        Assert.That(Audit(miss).Select(f => f.Code), Does.Not.Contain(code));
    }

    private static IEnumerable<string> Codes() => Cases.Keys;

    [Test]
    public void Library_IsCompleteAndCitesOnlyItsOwnArticles()
    {
        var law = LawLibrary.Turkey;
        var facts = law.Facts.Concat(Playbook.Default.Facts).Select(f => f.Code).ToList();
        var texts = law.Rules.SelectMany(r => r.Condition == null ? new[] { r.Title, r.Reason } : [r.Title, r.Reason, r.Condition])
            .Concat(law.Fields.Select(f => f.Name)).Concat(law.Sources.Values.Select(s => s.Name));

        Assert.Multiple(() =>
        {
            Assert.That(texts.All(t => new[] { "en", "ar", "tr" }.All(l => !string.IsNullOrWhiteSpace(t.GetValueOrDefault(l)))));
            Assert.That(facts, Is.Unique);
            Assert.That(law.Rules.SelectMany(r => r.Facts.Concat(r.Replaces)).Distinct(), Is.SubsetOf(facts));
            Assert.That(law.Rules.All(r => r.Articles.Count > 0));
            Assert.That(law.Rules.SelectMany(r => r.Articles).Distinct(), Is.EquivalentTo(law.Articles.Keys));
            Assert.That(law.Articles.Values.All(a => law.Sources.ContainsKey(a.Source) && a.Text.Count > 0 && a.Text.All(t => t.Length > 20)));
            Assert.That(law.Sources.Values.All(s => new Uri(s.Url).Host.EndsWith(".gov.tr")));
        });
    }

    [Test]
    public void Finding_QuotesTheOfficialText()
    {
        var finding = Audit(new("Services", Consumer, "GROSS_FAULT_EXCLUDED")).Single(f => f.Code == "TR-GEN-GROSS");

        var citation = finding.Citations.Single();
        Assert.That((citation.LawNumber, citation.Article), Is.EqualTo(("6098", "115")));
        Assert.That(citation.Text[0], Does.Contain("ağır kusurundan"));
        Assert.That((finding.Quote, finding.Approved), Is.EqualTo((Clause, false)));
    }

    [Test]
    public void NonCompeteWithoutAnEnd_IsOverTheLimit() =>
        Assert.That(Audit(new("Employment", Employment, "NON_COMPETE", Unlimited: true)).Select(f => f.Code), Does.Contain("TR-EMP-NONCOMPETE-LONG"));

    [Test]
    public void NumberThatIsNotInTheClause_KeepsTheRuleForReview()
    {
        var findings = Audit(new("Employment", Employment, "PROBATION", 2, "months"), "Trial period of 6 months.");

        Assert.That(findings.Single(f => f.Code == "TR-EMP-PROBATION").NeedsReview, Is.True);
    }

    [Test]
    public void RoleThatDoesNotShowTheConsumer_NeedsReview() =>
        Assert.That(Audit(new("Services", Consumer, "LOCK_IN", Role: UserRole.Other)).Single(f => f.FactCode == "LOCK_IN").NeedsReview, Is.True);

    [Test]
    public void SpecificRule_ReplacesTheGeneralFactInTheSameClause()
    {
        var findings = Audit(new("Lease", Private, "TENANT_PENALTY"), Clause, "PENALTY");

        Assert.That(findings.Where(f => f.ClauseId != "").Select(f => f.Code), Is.EqualTo(new[] { "TR-LEASE-PENALTY" }));
    }

    [Test]
    public void IncompleteReading_DoesNotCallASubjectMissing()
    {
        var clauses = new List<Clause> { new("C001", 1, Clause), new("C002", 1, "Not read.") };
        var reading = new ClauseReading(new Dictionary<string, ClauseCategory> { ["C001"] = ClauseCategory.Unknown }, []);

        var review = new LegalAuditor(LawLibrary.Turkey).Audit(
            clauses, reading, new ContractOverview { ContractType = "Lease" }, UserRole.Client, Private, "en");

        Assert.That(review.Findings, Is.Empty);
    }

    [TestCase("Lease", "Real estate and leases", Coverage.Core)]
    [TestCase("Energy", "Energy (electricity)", Coverage.Initial)]
    [TestCase("Confidentiality", null, null)]
    public void Review_SaysHowFarTheFieldIsCovered(string type, string? field, Coverage? coverage)
    {
        var review = Review(new(type, Business));

        Assert.That((review.Field, review.Coverage), Is.EqualTo((field, coverage)));
    }

    [Test]
    public void OnlyFactsThatCanMatter_AreAskedFor()
    {
        var codes = LawLibrary.Turkey.FactsFor("Lease", Private).Select(f => f.Code).ToList();

        Assert.That(codes, Does.Contain("RENT_DEPOSIT"));
        Assert.That(codes, Does.Not.Contain("PROBATION"));
    }

    [TestCase("2018-12-31", true)]
    [TestCase("2019-01-01", false)]
    [TestCase(null, false)]
    public void ContractSignedBeforeTheWording_SaysThatAnOlderTextMayApply(string? signedOn, bool earlier)
    {
        var review = Review(new("Lease", Private, "RENT_INCREASE"), signedOn: signedOn == null ? null : DateOnly.Parse(signedOn));

        var citation = review.Findings.Single(f => f.Code == "TR-LEASE-INCREASE").Citations.Single(c => c.Article == "344");
        Assert.That((citation.Since, citation.SignedEarlier), Is.EqualTo((new DateOnly(2019, 1, 1), earlier)));
    }

    /// <summary>The cap on renewals holds for old leases too, so no older text can apply.</summary>
    [Test]
    public void RuleThatReachesOlderContracts_DoesNotSayThatAnOlderTextMayApply()
    {
        var review = Review(new("Lease", Private, "RENT_INCREASE"), signedOn: new DateOnly(2015, 1, 1));

        var citation = review.Findings.Single(f => f.Code == "TR-LEASE-INCREASE").Citations.Single(c => c.Article == "Geçici 2");
        Assert.That((citation.Since, citation.SignedEarlier), Is.EqualTo(((DateOnly?)null, false)));
    }

    private static List<LegalFinding> Audit(Case c, string clause = Clause, params string[] moreFacts) => Review(c, clause, null, moreFacts).Findings;

    private static LegalReview Review(Case c, string clause = Clause, DateOnly? signedOn = null, params string[] moreFacts)
    {
        var facts = moreFacts.Select(code => new ClauseFact("C001", code, c.Harms, clause, null, "none", false)).ToList();
        if (c.Fact != null) facts.Add(new ClauseFact("C001", c.Fact, c.Harms, clause, c.Value, c.Unit, c.Unlimited));
        var reading = new ClauseReading(new Dictionary<string, ClauseCategory> { ["C001"] = c.Topic }, facts);
        var overview = new ContractOverview { IsContract = true, ContractType = c.Type, ContractLanguage = c.Language };
        return new LegalAuditor(LawLibrary.Turkey).Audit([new Clause("C001", 1, clause)], reading, overview, c.Role, c.Relation, "en", signedOn);
    }
}
