export type RiskLevel = 'Low' | 'Medium' | 'High' | 'Critical';

// Values match the UserRole enum on the server
export enum UserRole {
  Client = 1,
  ServiceProvider = 2,
  Employer = 3,
  Employee = 4,
  Other = 5
}

export enum GoverningLaw {
  Turkey = 1,
  Other = 2
}

// The server sets the relation itself for an employer or employee
export enum PartyRelation {
  Business = 1,
  Consumer = 2,
  Private = 3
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
  governingLaw: string;
  partyRelation: string;
  signedOn: string | null;
  report: AuditReport | null;
}

export interface AuditReport {
  id: string;
  language: string;
  status: string;
  errorMessage: string;
  contractType: string;
  playbookVersion: string;
  model: string;
  totalClauses: number;
  analyzedClauses: number;
  flaggedFindings: number;
  overallRiskScore: number;
  riskClassification: RiskLevel;
  executiveSummary: string;
  findings: AuditFinding[];
  legalReview: LegalReview | null; // null when the system does not cover the law of the contract
}

export interface LegalReview {
  country: string;
  libraryVersion: string;
  checkedOn: string;
  signedOn: string | null;
  field: string | null; // null when only the general rules apply to this type of contract
  coverage: 'Core' | 'Initial' | null;
  findings: LegalFinding[];
}

export interface LegalFinding {
  code: string;
  effect: 'Void' | 'LegalLimit' | 'FormRequired' | 'Adjustable' | 'Enforceable' | 'LawFillsGap' | 'LawyerQuestion';
  clauseId: string;
  quote: string; // empty when the finding is about the contract as a whole
  title: string;
  reason: string;
  condition: string;
  needsReview: boolean;
  approved: boolean;
  citations: LegalCitation[];
}

export interface LegalCitation {
  law: string;
  lawNumber: string;
  article: string;
  text: string[]; // official wording, in the language of the law
  url: string;
  since: string | null; // the day from which this wording applies; null when it also reaches older contracts
  signedEarlier: boolean; // the contract is older than this wording
}

export interface AuditFinding {
  id: string;
  clauseId: string;
  ruleCode: string;
  needsReview: boolean;
  verbatimQuote: string; // empty when the finding is about a missing clause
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
