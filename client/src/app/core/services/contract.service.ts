import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ContractSummary, ContractDetail, GoverningLaw, PartyRelation, UserRole } from '../models/contract.models';

export interface UploadRequest {
  file: File;
  role: UserRole;
  law: GoverningLaw;
  relation: PartyRelation | null; // only asked when the legal review needs it
  signedOn: string | null; // yyyy-mm-dd
}

export interface UploadResponse {
  contractId: string;
  auditReportId: string;
}

@Injectable({
  providedIn: 'root'
})
export class ContractService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiUrl}/contracts`;

  uploadContract({ file, role, law, relation, signedOn }: UploadRequest, language: string): Observable<UploadResponse> {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('userRole', role.toString());
    formData.append('governingLaw', law.toString());
    if (relation !== null) formData.append('partyRelation', relation.toString());
    if (signedOn !== null) formData.append('signedOn', signedOn);

    // We do not set Content-Type header manually when using FormData, 
    // the browser sets it automatically with the correct boundary.
    return this.http.post<UploadResponse>(`${this.apiUrl}/upload`, formData, {
      headers: { 'Accept-Language': language } // the report is written in this language
    });
  }

  getMyContracts(): Observable<ContractSummary[]> {
    return this.http.get<ContractSummary[]>(this.apiUrl);
  }

  getContractDetails(id: string): Observable<ContractDetail> {
    return this.http.get<ContractDetail>(`${this.apiUrl}/${id}`);
  }
}
