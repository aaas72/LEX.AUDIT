import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NgIconComponent, provideIcons } from '@ng-icons/core';
import { lucideDownload, lucideShieldAlert } from '@ng-icons/lucide';
import { TranslatePipe } from '@ngx-translate/core';
import { AuditReport, ContractDetail } from '../../../../core/models/contract.models';

@Component({
  selector: 'app-audit-results',
  standalone: true,
  imports: [CommonModule, NgIconComponent, TranslatePipe],
  providers: [provideIcons({ lucideDownload, lucideShieldAlert })],
  templateUrl: './audit-results.component.html',
  styles: ``
})
export class AuditResultsComponent {
  @Input({ required: true }) contract!: ContractDetail;

  get report(): AuditReport {
    return this.contract.report!;
  }

  // The browser's own PDF output keeps Arabic and Turkish text correct
  exportPdf() {
    window.print();
  }
}
