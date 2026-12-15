export type UserRole = 'Applicant' | 'Officer' | 'Admin';
export type Gender = 'Male' | 'Female';
export type EducationBase = 'Grade9' | 'Grade11';
export type EducationForm = 'FullTime' | 'PartTime' | 'Extramural';
export type EducationBasis = 'Budget' | 'Paid';
export type ApplicationStatus =
  | 'Draft'
  | 'Submitted'
  | 'UnderReview'
  | 'NeedsCorrection'
  | 'Accepted'
  | 'Rejected'
  | 'Enrolled';
export type EnrollmentStatus = 'Submitted' | 'Accepted' | 'Rejected' | 'Enrolled';
export type DocumentType =
  | 'Passport'
  | 'Certificate'
  | 'Snils'
  | 'Medical086u'
  | 'Photo'
  | 'Other';
export type DocumentVerificationStatus = 'Pending' | 'Verified' | 'Rejected';
export type DormitoryRequestStatus = 'Pending' | 'Approved' | 'Rejected';

export interface RoleTokenItem {
  id: number;
  token: string;
  targetRole: UserRole;
  issuedByEmail: string;
  expiresAt: string;
  isUsed: boolean;
  usedByEmail?: string | null;
  usedAt?: string | null;
  createdAt: string;
}

export interface StudentListItem {
  id: number;
  userId: number;
  fullName: string;
  email: string;
  phone?: string | null;
  isStudent: boolean;
  livesInDormitory: boolean;
  groupId?: number | null;
  groupName?: string | null;
}

export interface DormitoryRequestItem {
  id: number;
  applicantId: number;
  applicantFullName: string;
  applicantEmail: string;
  isStudent: boolean;
  livesInDormitory: boolean;
  groupName?: string | null;
  preferredRoomType: string;
  hasBenefit: boolean;
  comment?: string | null;
  status: DormitoryRequestStatus;
  reviewComment?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface LoginChallenge {
  requiresTwoFactor: boolean;
  challengeToken: string;
  email: string;
  expiresAt: string;
  deliveryMethod: string;
  sentViaSmtp: boolean;
  message: string;
  devCodeHint?: string | null;
}

export interface UserSummary {
  id: number;
  email: string;
  role: UserRole;
  roleName: string;
  isActive: boolean;
  createdAt: string;
  displayName: string;
  applicantId?: number | null;
  employeeId?: number | null;
  isStudent?: boolean | null;
  livesInDormitory?: boolean | null;
}

export interface AuthResponse {
  token: string;
  expiresAt: string;
  user: UserSummary;
}

export interface ApplicantProfile {
  id: number;
  userId: number;
  email: string;
  lastName?: string | null;
  firstName?: string | null;
  middleName?: string | null;
  birthDate?: string | null;
  gender?: Gender | null;
  phone?: string | null;
  address?: string | null;
  isStudent: boolean;
  livesInDormitory: boolean;
  snils?: string | null;
  passportSeriesNumber?: string | null;
  passportIssuedBy?: string | null;
  passportIssueDate?: string | null;
  educationBase?: EducationBase | null;
  previousSchoolName?: string | null;
  certificateNumber?: string | null;
  certificateIssueDate?: string | null;
  averageCertificateScore?: number | null;
  completenessPercent: number;
  isEditable: boolean;
  updatedAt: string;
}

export interface ApplicantDashboard {
  greetingName: string;
  isStudent: boolean;
  livesInDormitory: boolean;
  enrolledGroupName?: string | null;
  profileCompletenessPercent: number;
  hasSnils: boolean;
  averageCertificateScore?: number | null;
  totalApplications: number;
  submittedApplications: number;
  totalDocuments: number;
  verifiedDocuments: number;
  pendingOcrConfirmations: number;
  campaignName: string;
  isAdmissionOpen: boolean;
  receptionDeadline?: string | null;
}

export interface Organization {
  id: number;
  name: string;
  shortName: string;
  city: string;
  address?: string | null;
  isActive: boolean;
  programsCount: number;
}

export interface SubjectItem {
  id: number;
  name: string;
  code: string;
  programsCount: number;
  groupsCount: number;
}

export interface StudentGroup {
  id: number;
  name: string;
  subjectId: number;
  subjectName: string;
  subjectCode: string;
  admissionYear: number;
  course: number;
  studentsCount: number;
}

export interface StudyProgram {
  id: number;
  organizationId: number;
  organizationName: string;
  organizationShortName: string;
  subjectId: number;
  name: string;
  code: string;
  educationLevel: string;
  baseEducation: EducationBase;
  educationForm: EducationForm;
  educationBasis: EducationBasis;
  durationMonths: number;
  budgetSeats: number;
  paidSeats: number;
  requiresMedicalCertificate: boolean;
  requiresEntranceTest: boolean;
  description?: string | null;
  isActive: boolean;
}

export interface ApplicationListItem {
  id: number;
  applicantId: number;
  applicantFullName: string;
  applicantEmail: string;
  isStudent: boolean;
  livesInDormitory: boolean;
  snils?: string | null;
  averageCertificateScore?: number | null;
  programId: number;
  subjectId: number;
  programCode: string;
  programName: string;
  organizationShortName: string;
  baseEducation: EducationBase;
  educationForm: EducationForm;
  educationBasis: EducationBasis;
  requiresMedicalCertificate: boolean;
  priority: number;
  originalSubmitted: boolean;
  status: ApplicationStatus;
  enrollmentStatus?: EnrollmentStatus | null;
  groupId?: number | null;
  groupName?: string | null;
  comment?: string | null;
  documentsCount: number;
  createdAt: string;
  submittedAt?: string | null;
}

export interface ApplicationEnrollmentItem {
  id: number;
  applicationId: number;
  applicantId: number;
  applicantFullName: string;
  isStudent: boolean;
  programId: number;
  programCode: string;
  programName: string;
  subjectId: number;
  status: EnrollmentStatus;
  groupId?: number | null;
  groupName?: string | null;
  updatedAt: string;
}

export interface CertificateGrade {
  subject: string;
  grade: number;
}

export interface RecognizedFields {
  lastName?: string | null;
  firstName?: string | null;
  middleName?: string | null;
  birthDate?: string | null;
  gender?: string | null;
  passportSeriesNumber?: string | null;
  passportIssuedBy?: string | null;
  passportIssueDate?: string | null;
  fullName?: string | null;
  institutionName?: string | null;
  issueDate?: string | null;
  documentNumber?: string | null;
  educationBase?: string | null;
  grades: CertificateGrade[];
  calculatedAverageScore?: number | null;
  snils?: string | null;
}

export interface RecognizedData {
  id: number;
  documentId: number;
  extractedText: string;
  fields: RecognizedFields;
  confidence?: number | null;
  engineUsed: string;
  isConfirmed: boolean;
  processedAt: string;
  confirmedAt?: string | null;
  warningMessage?: string | null;
}

export interface OcrHealth {
  tesseractAvailable: boolean;
  tesseractVersion?: string | null;
  russianLanguagePackAvailable: boolean;
  englishLanguagePackAvailable: boolean;
  pythonAvailable: boolean;
  paddleOcrAvailable: boolean;
  easyOcrAvailable: boolean;
  pdfTextExtractionAvailable: boolean;
  externalOpenAiConfigured: boolean;
  diagnosticMessage: string;
  installInstructions: string;
}

export interface DocumentItem {
  id: number;
  applicantId: number;
  applicationId: number;
  documentType: DocumentType;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: string;
  verificationStatus: DocumentVerificationStatus;
  verificationComment?: string | null;
  hasRecognizedData: boolean;
  recognizedData?: RecognizedData | null;
}

export interface ApplicationHistoryItem {
  id: number;
  oldStatus: ApplicationStatus;
  newStatus: ApplicationStatus;
  changedBy: number;
  changedByName: string;
  changedAt: string;
  comment?: string | null;
}

export interface ApplicationDetail {
  summary: ApplicationListItem;
  applicant: ApplicantProfile;
  documents: DocumentItem[];
  history: ApplicationHistoryItem[];
}

export interface CompetitiveRankingItem {
  rank: number;
  applicationId: number;
  applicantId: number;
  applicantDisplay: string;
  snilsMasked?: string | null;
  programId: number;
  programCode: string;
  programName: string;
  educationBasis: EducationBasis;
  priority: number;
  averageCertificateScore: number;
  originalSubmitted: boolean;
  status: ApplicationStatus;
  submittedAt?: string | null;
  isCurrentApplicant: boolean;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface AdminStats {
  totalApplicants: number;
  totalStudents: number;
  totalDormitoryStudents: number;
  pendingDormitoryRequests: number;
  totalApplications: number;
  draftApplications: number;
  submittedApplications: number;
  underReviewApplications: number;
  needsCorrectionApplications: number;
  acceptedApplications: number;
  rejectedApplications: number;
  enrolledApplications: number;
  totalOrganizations: number;
  totalPrograms: number;
  totalSubjects: number;
  totalGroups: number;
  totalDocuments: number;
  byProgram: {
    programId: number;
    code: string;
    name: string;
    totalCount: number;
    acceptedCount: number;
    enrolledCount: number;
    budgetSeats: number;
  }[];
}

export interface UserManagementItem {
  id: number;
  email: string;
  role: UserRole;
  isActive: boolean;
  createdAt: string;
  fullName: string;
  position?: string | null;
  department?: string | null;
  isStudent?: boolean | null;
  applicationsCount: number;
}

export interface SystemSettings {
  id: number;
  campaignName: string;
  isAdmissionOpen: boolean;
  maxApplicationsPerApplicant: number;
  receptionDeadline?: string | null;
  requireOcrConfirmationBeforeSubmit: boolean;
  updatedAt: string;
}

export interface ApiTokenItem {
  id: number;
  name: string;
  token: string;
  role: UserRole;
  createdByEmail: string;
  isRevoked: boolean;
  lastUsedAt?: string | null;
  createdAt: string;
}

export interface MasterTokenInfo {
  isConfigured: boolean;
  masterToken?: string | null;
  headerExamples: string;
}
