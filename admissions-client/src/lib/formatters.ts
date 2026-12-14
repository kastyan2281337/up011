import {
  ApplicationStatus,
  DocumentType,
  DocumentVerificationStatus,
  DormitoryRequestStatus,
  EducationBase,
  EducationBasis,
  EducationForm,
  EnrollmentStatus,
  Gender,
  UserRole,
} from '../types/api';

export const STATUS_LABELS: Record<ApplicationStatus, string> = {
  Draft: 'Черновик',
  Submitted: 'Подано (Отправлено)',
  UnderReview: 'На проверке',
  NeedsCorrection: 'Требуются исправления',
  Accepted: 'Принято',
  Rejected: 'Отказ',
  Enrolled: 'Поступил',
};

export const STATUS_COLORS: Record<ApplicationStatus, string> = {
  Draft: 'bg-slate-100 text-slate-700 border-slate-200',
  Submitted: 'bg-sky-50 text-sky-700 border-sky-200',
  UnderReview: 'bg-blue-50 text-blue-700 border-blue-200',
  NeedsCorrection: 'bg-amber-50 text-amber-800 border-amber-200',
  Accepted: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Rejected: 'bg-red-50 text-red-700 border-red-200',
  Enrolled: 'bg-indigo-50 text-indigo-700 border-indigo-200',
};

export const ENROLLMENT_STATUS_LABELS: Record<EnrollmentStatus, string> = {
  Submitted: 'Подано',
  Accepted: 'Принято',
  Rejected: 'Отказ',
  Enrolled: 'Поступил',
};

export const ENROLLMENT_STATUS_COLORS: Record<EnrollmentStatus, string> = {
  Submitted: 'bg-sky-50 text-sky-700 border-sky-200',
  Accepted: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Rejected: 'bg-red-50 text-red-700 border-red-200',
  Enrolled: 'bg-indigo-50 text-indigo-700 border-indigo-200',
};

export const DOC_TYPE_LABELS: Record<DocumentType, string> = {
  Passport: 'Паспорт',
  Certificate: 'Аттестат / диплом',
  Snils: 'СНИЛС',
  Medical086u: 'Медсправка 086/у',
  Photo: 'Фотография 3×4',
  Other: 'Дополнительный документ',
};

export const DOC_VERIFY_LABELS: Record<DocumentVerificationStatus, string> = {
  Pending: 'На проверке',
  Verified: 'Подтверждён',
  Rejected: 'Отклонён',
};

export const DOC_VERIFY_COLORS: Record<DocumentVerificationStatus, string> = {
  Pending: 'bg-slate-100 text-slate-700 border-slate-200',
  Verified: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Rejected: 'bg-red-50 text-red-700 border-red-200',
};

export const DORMITORY_STATUS_LABELS: Record<DormitoryRequestStatus, string> = {
  Pending: 'На рассмотрении',
  Approved: 'Одобрено',
  Rejected: 'Отклонено',
};

export const DORMITORY_STATUS_COLORS: Record<DormitoryRequestStatus, string> = {
  Pending: 'bg-sky-50 text-sky-700 border-sky-200',
  Approved: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Rejected: 'bg-red-50 text-red-700 border-red-200',
};

export const EDU_BASE_LABELS: Record<EducationBase, string> = {
  Grade9: 'На базе 9 классов',
  Grade11: 'На базе 11 классов',
};

export const EDU_FORM_LABELS: Record<EducationForm, string> = {
  FullTime: 'Очная',
  PartTime: 'Очно-заочная',
  Extramural: 'Заочная',
};

export const EDU_BASIS_LABELS: Record<EducationBasis, string> = {
  Budget: 'Бюджет',
  Paid: 'Платное',
};

export const GENDER_LABELS: Record<Gender, string> = {
  Male: 'Мужской',
  Female: 'Женский',
};

export const ROLE_LABELS: Record<UserRole, string> = {
  Applicant: 'Абитуриент',
  Officer: 'Сотрудник приёмной комиссии',
  Admin: 'Администратор',
};

export function formatDateTime(iso?: string | null): string {
  if (!iso) return '—';
  return new Date(iso).toLocaleString('ru-RU', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function formatDate(iso?: string | null): string {
  if (!iso) return '—';
  const d = iso.includes('T') ? new Date(iso) : new Date(`${iso}T00:00:00`);
  return d.toLocaleDateString('ru-RU');
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} Б`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} КБ`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} МБ`;
}
