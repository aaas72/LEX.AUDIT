export type RiskLevel = 'Low' | 'Medium' | 'High' | 'Critical';

// Values match the UserRole enum on the server
export enum UserRole {
  Client = 1,
  ServiceProvider = 2,
  Employer = 3,
  Employee = 4,
  Other = 5
}

export interface ContractSummary {
  id: string;
  fileName: string;
  uploadedAt: string;
  status: string; // AuditStatus on the server, or "NoReport"
  riskLevel: RiskLevel | null;
  overallRiskScore: number | null;
}

export interface ContractDetail {
  id: string;
  fileName: string;
  uploadedAt: string;
  userPartyRole: keyof typeof UserRole;
  report: AuditReport | null;
}

export interface AuditReport {
  id: string;
  language: string;
  status: string;
  errorMessage: string;
  analyzedClauses: number;
  flaggedFindings: number;
  overallRiskScore: number;
  riskClassification: RiskLevel;
  executiveSummary: string;
  findings: AuditFinding[];
}

export interface AuditFinding {
  id: string;
  clauseId: string;
  verbatimQuote: string;
  riskTitle: string;
  riskLevel: RiskLevel;
  reasoningText: string;
  worstCaseScenario: string;
  alternatives: RedlineAlternative[];
}

export interface RedlineAlternative {
  level: string;
  label: string;
  redlinedText: string;
  justification: string;
}
