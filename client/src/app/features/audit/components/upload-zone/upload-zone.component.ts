import { TranslatePipe } from '@ngx-translate/core';
import { Component, EventEmitter, Output, inject, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NgIconComponent, provideIcons } from '@ng-icons/core';
import { heroDocumentArrowUp } from '@ng-icons/heroicons/outline';
import { UserRole } from '../../../../core/models/contract.models';

export interface UploadRequest {
  file: File;
  role: UserRole;
}

@Component({
  selector: 'app-upload-zone',
  standalone: true,
  imports: [CommonModule, NgIconComponent, TranslatePipe],
  providers: [provideIcons({ heroDocumentArrowUp })],
  templateUrl: './upload-zone.component.html',
  styles: ``
})
export class UploadZoneComponent {
  @Input() errorMessage = '';
  @Output() uploadRequested = new EventEmitter<UploadRequest>();

  readonly roles = [
    { value: UserRole.Client, labelKey: 'AUDIT.ROLES.Client' },
    { value: UserRole.ServiceProvider, labelKey: 'AUDIT.ROLES.ServiceProvider' },
    { value: UserRole.Employer, labelKey: 'AUDIT.ROLES.Employer' },
    { value: UserRole.Employee, labelKey: 'AUDIT.ROLES.Employee' },
    { value: UserRole.Other, labelKey: 'AUDIT.ROLES.Other' }
  ];
  selectedRole: UserRole | null = null;
  isDragging = false;

  selectRole(role: UserRole) {
    this.selectedRole = role;
    this.errorMessage = '';
  }

  openFilePicker(input: HTMLInputElement) {
    if (this.requireRole()) {
      input.click();
    }
  }

  onDragOver(event: DragEvent) {
    event.preventDefault();
    this.isDragging = true;
  }

  onDragLeave(event: DragEvent) {
    event.preventDefault();
    this.isDragging = false;
  }

  onDrop(event: DragEvent) {
    event.preventDefault();
    this.isDragging = false;
    
    if (event.dataTransfer?.files && event.dataTransfer.files.length > 0) {
      const file = event.dataTransfer.files[0];
      this.handleFile(file);
    }
  }

  onFileSelected(event: any) {
    if (event.target.files && event.target.files.length > 0) {
      const file = event.target.files[0];
      this.handleFile(file);
    }
  }

  private handleFile(file: File) {
    if (!this.requireRole()) return;

    if (file.type !== 'application/pdf' && !file.name.toLowerCase().endsWith('.pdf')) {
      this.errorMessage = 'AUDIT.UPLOAD.ERROR_PDF_ONLY';
      return;
    }

    this.uploadRequested.emit({ file, role: this.selectedRole! });
  }

  // The same clause can protect one party and harm the other, so the audit needs the role first
  private requireRole(): boolean {
    if (this.selectedRole !== null) return true;
    this.errorMessage = 'AUDIT.UPLOAD.ERROR_ROLE';
    return false;
  }
}
