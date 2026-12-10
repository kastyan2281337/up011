import {
  DOC_VERIFY_COLORS,
  DOC_VERIFY_LABELS,
  STATUS_COLORS,
  STATUS_LABELS,
} from '../lib/formatters';
import { ApplicationStatus, DocumentVerificationStatus } from '../types/api';

export function StatusBadge({ status }: { status: ApplicationStatus }) {
  return (
    <span
      className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium ${STATUS_COLORS[status]}`}
    >
      {STATUS_LABELS[status]}
    </span>
  );
}

export function DocumentVerifyBadge({ status }: { status: DocumentVerificationStatus }) {
  return (
    <span
      className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium ${DOC_VERIFY_COLORS[status]}`}
    >
      {DOC_VERIFY_LABELS[status]}
    </span>
  );
}
