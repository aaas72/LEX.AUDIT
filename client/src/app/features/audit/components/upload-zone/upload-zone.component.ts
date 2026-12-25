import { TranslatePipe } from '@ngx-translate/core';
import { Component, EventEmitter, Output, inject, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NgIconComponent, provideIcons } from '@ng-icons/core';
import { heroDocumentArrowUp } from '@ng-icons/heroicons/outline';
import { GoverningLaw, PartyRelation, UserRole } from '../../../../core/models/contract.models';
import { UploadRequest } from '../../../../core/services/contract.service';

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

  readonly GoverningLaw = GoverningLaw;
  readonly roles = [
    { value: UserRole.Client, labelKey: 'AUDIT.ROLES.Client' },
    { value: UserRole.ServiceProvider, labelKey: 'AUDIT.ROLES.ServiceProvider' },
    { value: UserRole.Employer, labelKey: 'AUDIT.ROLES.Employer' },
    { value: UserRole.Employee, labelKey: 'AUDIT.ROLES.Employee' },
    { value: UserRole.Other, labelKey: 'AUDIT.ROLES.Other' }
  ];
  readonly laws = [
    { value: GoverningLaw.Turkey, labelKey: 'AUDIT.LAWS.Turkey' },
    { value: GoverningLaw.Other, labelKey: 'AUDIT.LAWS.Other' }
  ];
  readonly relations = [
    { value: PartyRelation.Business, labelKey: 'AUDIT.RELATIONS.Business' },
    { value: PartyRelation.Consumer, labelKey: 'AUDIT.RELATIONS.Consumer' },
    { value: PartyRelation.Private, labelKey: 'AUDIT.RELATIONS.Private' }
  ];
  selectedRole: UserRole | null = null;
  selectedLaw: GoverningLaw | null = null;
  selectedRelation: PartyRelation | null = null;
  signedOn = ''; // empty when the contract is not signed or the date is unknown
  readonly today = new Date().toLocaleDateString('en-CA'); // the format of a date input
  isDragging = false;

  selectRole(role: UserRole) {
    this.selectedRole = role;
    this.errorMessage = '';
  }

  selectLaw(law: GoverningLaw) {
    this.selectedLaw = law;
    this.errorMessage = '';
  }

  selectRelation(relation: PartyRelation) {
    this.selectedRelation = relation;
    this.errorMessage = '';
  }

  // Turkish law treats a consumer, a business and a private person differently. An employment role already says enough.
  get needsRelation(): boolean {
    return this.selectedLaw === GoverningLaw.Turkey
      && this.selectedRole !== null
      && this.selectedRole !== UserRole.Employer
      && this.selectedRole !== UserRole.Employee;
  }

  openFilePicker(input: HTMLInputElement) {
    if (this.requireAnswers()) {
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
    if (!this.requireAnswers()) return;

    if (file.type !== 'application/pdf' && !file.name.toLowerCase().endsWith('.pdf')) {
      this.errorMessage = 'AUDIT.UPLOAD.ERROR_PDF_ONLY';
      return;
    }

    this.uploadRequested.emit({
      file,
      role: this.selectedRole!,
      law: this.selectedLaw!,
      relation: this.needsRelation ? this.selectedRelation : null,
      signedOn: this.selectedLaw === GoverningLaw.Turkey && this.signedOn ? this.signedOn : null
    });
  }

  // The same clause can protect one party and harm the other, and be valid under one law and void under another
  private requireAnswers(): boolean {
    this.errorMessage =
      this.selectedRole === null ? 'AUDIT.UPLOAD.ERROR_ROLE'
      : this.selectedLaw === null ? 'AUDIT.UPLOAD.ERROR_LAW'
      : this.needsRelation && this.selectedRelation === null ? 'AUDIT.UPLOAD.ERROR_RELATION'
      : '';
    return this.errorMessage === '';
  }
}
