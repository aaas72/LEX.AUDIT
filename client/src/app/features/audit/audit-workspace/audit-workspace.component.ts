import { Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { UploadRequest, UploadZoneComponent } from '../components/upload-zone/upload-zone.component';
import { ScanningProgressComponent } from '../components/scanning-progress/scanning-progress.component';
import { AuditResultsComponent } from '../components/audit-results/audit-results.component';
import { LanguageSelectorComponent } from '../../../shared/components/ui/language-selector/language-selector.component';
import { TranslatePipe } from '@ngx-translate/core';
import { LanguageService } from '../../../core/services/language.service';
import { ContractService } from '../../../core/services/contract.service';
import { ContractDetail } from '../../../core/models/contract.models';
import { UserService } from '../../../core/services/user.service';
import { NgIconComponent, provideIcons } from '@ng-icons/core';
import { lucideArrowLeft, lucideArrowRight } from '@ng-icons/lucide';

export type AuditState = 'upload' | 'processing' | 'loading' | 'results' | 'unavailable';

@Component({
  selector: 'app-audit-workspace',
  standalone: true,
  imports: [
    CommonModule, 
    RouterModule, 
    UploadZoneComponent, 
    ScanningProgressComponent, 
    AuditResultsComponent, 
    LanguageSelectorComponent, 
    TranslatePipe,
    NgIconComponent
  ],
  providers: [
    provideIcons({ lucideArrowLeft, lucideArrowRight })
  ],
  templateUrl: './audit-workspace.component.html',
  styles: ``
})
export class AuditWorkspaceComponent implements OnInit {
  public langService = inject(LanguageService);
  private contractService = inject(ContractService);
  private userService = inject(UserService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  currentState: AuditState = 'upload';
  uploadedFile: File | null = null;
  contract: ContractDetail | null = null;
  errorMessage = '';

  ngOnInit() {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const id = params.get('id');
      if (id) {
        this.loadReport(id);
      }
    });
  }

  onUpload({ file, role }: UploadRequest) {
    this.uploadedFile = file;
    this.currentState = 'processing';
    this.errorMessage = '';
    
    // First verify the API Key is active
    this.userService.verifyApiKey().subscribe({
      next: (res) => {
        if (!res.isValid) {
          this.showUploadError('AUDIT.UPLOAD.ERROR_API_KEY');
          return;
        }
        
        // Key is valid, proceed with upload
        this.processUpload(file, role);
      },
      error: () => this.showUploadError('AUDIT.UPLOAD.ERROR_API_KEY_CHECK')
    });
  }

  private processUpload(file: File, role: UploadRequest['role']) {
    this.contractService.uploadContract(file, role, this.langService.currentLang()).subscribe({
      next: ({ contractId }) => this.router.navigate(['/audit', contractId]),
      error: (err) => this.showUploadError(this.uploadErrorMessage(err))
    });
  }

  private loadReport(id: string) {
    this.currentState = 'loading';
    this.contractService.getContractDetails(id).subscribe({
      next: (contract) => {
        this.contract = contract;
        if (contract.report?.status === 'Completed') {
          this.currentState = 'results';
        } else {
          this.errorMessage = contract.report?.errorMessage || 'AUDIT.RESULTS.NO_REPORT';
          this.currentState = 'unavailable';
        }
      },
      error: (err) => {
        this.errorMessage = err.status === 404 ? 'AUDIT.RESULTS.NOT_FOUND' : 'AUDIT.RESULTS.LOAD_FAILED';
        this.currentState = 'unavailable';
      }
    });
  }

  private showUploadError(message: string) {
    this.currentState = 'upload';
    this.errorMessage = message;
  }

  private uploadErrorMessage(err: any): string {
    if (err.error?.errors) {
      // ASP.NET Core Validation Problem Details
      const firstKey = Object.keys(err.error.errors)[0];
      return err.error.errors[firstKey][0];
    }
    if (err.error?.error) return err.error.error; // Specific reason provided by backend
    if (err.error?.title) return err.error.title;
    if (err.status === 0) return 'AUDIT.UPLOAD.ERROR_NETWORK';
    if (err.status === 500) return 'AUDIT.UPLOAD.ERROR_SERVER';
    return 'AUDIT.UPLOAD.ERROR_GENERIC';
  }
}
