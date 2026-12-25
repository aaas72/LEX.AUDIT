import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { environment } from '../../../../environments/environment';
import { ContractDetail, UserRole } from '../../../core/models/contract.models';
import { AuditWorkspaceComponent } from './audit-workspace.component';

const contract: ContractDetail = {
  id: 'c1',
  fileName: 'supply.pdf',
  uploadedAt: '2026-01-02T00:00:00Z',
  userPartyRole: 'Client',
  report: {
    id: 'r1', language: 'en', status: 'Completed', errorMessage: '', playbookVersion: 'v1', model: 'm1', totalClauses: 11, analyzedClauses: 9, flaggedFindings: 1,
    overallRiskScore: 51, riskClassification: 'High', executiveSummary: 'One-sided supply contract.',
    findings: [{
      id: 'f1', clauseId: 'C001', ruleCode: 'LIABILITY_LIMITED', needsReview: false, verbatimQuote: 'Liability is capped at USD 10.', riskTitle: 'Liability', riskLevel: 'High',
      reasoningText: 'Low cap.', worstCaseScenario: '', alternatives: []
    }]
  }
};

describe('AuditWorkspaceComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideTranslateService(),
        provideRouter([
          { path: 'audit', component: AuditWorkspaceComponent },
          { path: 'audit/:id', component: AuditWorkspaceComponent }
        ])
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  it('shows the saved report of the contract in the address', async () => {
    const harness = await RouterTestingHarness.create('/audit/c1');
    http.expectOne(`${environment.apiUrl}/contracts/c1`).flush(contract);
    harness.detectChanges();

    const text = harness.routeNativeElement!.textContent!;
    for (const expected of ['supply.pdf', '51', '9', 'One-sided supply contract.', 'Liability is capped at USD 10.']) {
      expect(text).toContain(expected);
    }
  });

  it('marks unconfirmed findings, missing clauses and unread clauses', async () => {
    const [finding] = contract.report!.findings;
    const harness = await RouterTestingHarness.create('/audit/c1');
    http.expectOne(`${environment.apiUrl}/contracts/c1`).flush({
      ...contract, report: { ...contract.report!, findings: [{ ...finding, needsReview: true }, { ...finding, verbatimQuote: '' }] }
    });
    harness.detectChanges();

    const text = harness.routeNativeElement!.textContent!;
    expect(text.split('AUDIT.RESULTS.NEEDS_REVIEW_NOTE').length).toBe(2);
    expect(text.split('AUDIT.RESULTS.MISSING_FROM_CONTRACT').length).toBe(2);
    expect(text).toContain('AUDIT.RESULTS.UNREAD');
  });

  it('shows no score when the audit failed', async () => {
    const harness = await RouterTestingHarness.create('/audit/c1');
    http.expectOne(`${environment.apiUrl}/contracts/c1`).flush({
      ...contract, report: { ...contract.report!, status: 'Failed', errorMessage: 'AUDIT.UPLOAD.ERROR_ANALYSIS' }
    });
    harness.detectChanges();

    expect(harness.routeNativeElement!.textContent).toContain('AUDIT.UPLOAD.ERROR_ANALYSIS');
    expect(harness.routeNativeElement!.querySelector('app-audit-results')).toBeNull();
  });

  it('sends the chosen role and language, then opens the new report', async () => {
    const harness = await RouterTestingHarness.create();
    const component = await harness.navigateByUrl('/audit', AuditWorkspaceComponent);
    component.langService.setLanguage('tr');
    component.onUpload({ file: new File(['x'], 'a.pdf', { type: 'application/pdf' }), role: UserRole.Employee });

    http.expectOne(r => r.url.endsWith('/api-key/verify')).flush({ isValid: true });
    const upload = http.expectOne(`${environment.apiUrl}/contracts/upload`);
    expect(upload.request.body.get('userRole')).toBe('4');
    expect(upload.request.headers.get('Accept-Language')).toBe('tr');
    upload.flush({ contractId: 'c1', auditReportId: 'r1' });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/audit/c1');
  });
});
