import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { NgIconComponent, provideIcons } from '@ng-icons/core';
import { lucideDownload, lucideShieldAlert } from '@ng-icons/lucide';
import { TranslatePipe } from '@ngx-translate/core';
import { AuditReport, ContractDetail } from '../../../../core/models/contract.models';

@Component({
  selector: 'app-audit-results',
  standalone: true,
  imports: [CommonModule, RouterLink, NgIconComponent, TranslatePipe],
  providers: [provideIcons({ lucideDownload, lucideShieldAlert })],
  templateUrl: './audit-results.component.html',
  styles: ``
})
export class AuditResultsComponent {
  @Input({ required: true }) contract!: ContractDetail;

  get report(): AuditReport {
    return this.contract.report!;
  }

  // Reports from before clause counting have a total of 0
  get unreadClauses(): number {
    return Math.max(0, this.report.totalClauses - this.report.analyzedClauses);
  }

  get hasUnapprovedRules(): boolean {
    return this.report.legalReview!.findings.some(f => !f.approved);
  }

  // The browser's own PDF output keeps Arabic and Turkish text correct
  exportPdf() {
    window.print();
  }
}
