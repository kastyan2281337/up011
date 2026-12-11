import React, { useEffect, useState } from 'react';
import { ArrowLeft, CheckCircle2, Eye, FileScan, XCircle } from 'lucide-react';
import { DocumentPreviewModal } from '../components/DocumentPreviewModal';
import { DocumentVerifyBadge, StatusBadge } from '../components/StatusBadge';
import { apiClient } from '../lib/apiClient';
import {
  DOC_TYPE_LABELS,
  EDU_BASE_LABELS,
  EDU_BASIS_LABELS,
  EDU_FORM_LABELS,
  GENDER_LABELS,
  STATUS_LABELS,
  formatDate,
  formatDateTime,
  formatFileSize,
} from '../lib/formatters';
import { Link, useParams } from '../lib/router';
import { ApplicationDetail, ApplicationStatus, DocumentItem, StudentGroup } from '../types/api';

export function OfficerApplicationDetailPage() {
  const { id } = useParams<{ id: string }>();

  const [detail, setDetail] = useState<ApplicationDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const [newStatus, setNewStatus] = useState<ApplicationStatus>('UnderReview');
  const [selectedGroupId, setSelectedGroupId] = useState<number | ''>('');
  const [groups, setGroups] = useState<StudentGroup[]>([]);
  const [statusComment, setStatusComment] = useState('');
  const [savingStatus, setSavingStatus] = useState(false);

  const [docComments, setDocComments] = useState<Record<number, string>>({});
  const [previewDoc, setPreviewDoc] = useState<DocumentItem | null>(null);

  const loadDetail = async () => {
    if (!id) return;
    setLoading(true);
    try {
      const data = await apiClient.get<ApplicationDetail>(`/applications/${id}`);
      setDetail(data);
      setNewStatus(data.summary.status);
      setSelectedGroupId(data.summary.groupId ?? '');
      const subjectGroups = await apiClient.get<StudentGroup[]>('/groups', {
        subjectId: data.summary.subjectId,
      });
      setGroups(subjectGroups);
      if (!data.summary.groupId && subjectGroups[0]) {
        setSelectedGroupId(subjectGroups[0].id);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки заявления.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadDetail();
  }, [id]);

  const handleStatusChange = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!id) return;
    setError(null);
    setSuccess(null);
    setSavingStatus(true);
    try {
      await apiClient.patch(`/applications/${id}/status`, {
        newStatus,
        groupId: newStatus === 'Enrolled' && selectedGroupId ? Number(selectedGroupId) : null,
        comment: statusComment.trim() || null,
      });
      setStatusComment('');
      setSuccess('Статус заявления обновлён и записан в историю.');
      await loadDetail();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось изменить статус.');
    } finally {
      setSavingStatus(false);
    }
  };

  const handleVerifyDocument = async (docId: number, status: 'Verified' | 'Rejected') => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.patch(`/documents/${docId}/verify`, {
        verificationStatus: status,
        comment: docComments[docId]?.trim() || null,
      });
      setSuccess(status === 'Verified' ? 'Документ подтверждён.' : 'Документ отклонён с комментарием.');
      await loadDetail();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка проверки документа.');
    }
  };

  const handleRunOcr = async (docId: number) => {
    setError(null);
    try {
      await apiClient.post(`/ocr/documents/${docId}/recognize`, { allowExternalAiConsent: false });
      setSuccess('OCR-распознавание документа выполнено.');
      await loadDetail();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка OCR.');
    }
  };

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка заявления...</div>;
  if (!detail) return <div className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</div>;

  const { summary, applicant, documents, history } = detail;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <Link to="/officer" className="btn-secondary py-1.5 text-xs">
            <ArrowLeft className="h-3.5 w-3.5" /> К списку
          </Link>
          <div>
            <h1 className="text-xl font-bold text-slate-900">{summary.applicantFullName}</h1>
            <p className="text-xs text-slate-500">
              {summary.programCode} {summary.programName} ({summary.organizationShortName}) • Приоритет {summary.priority}
            </p>
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {summary.isStudent && (
            <span className="inline-flex items-center rounded-full border border-indigo-200 bg-indigo-50 px-2.5 py-0.5 text-xs font-semibold text-indigo-700">
              Студент {summary.groupName ? `• ${summary.groupName}` : ''}
            </span>
          )}
          <StatusBadge status={summary.status} />
        </div>
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      <div className="grid gap-6 lg:grid-cols-12">
        <div className="space-y-6 lg:col-span-7">
          <div className="card p-6">
            <h2 className="mb-4 text-base font-semibold text-slate-900">Персональные данные абитуриента</h2>
            <dl className="grid gap-3 text-xs sm:grid-cols-2">
              <div>
                <dt className="text-slate-500">ФИО</dt>
                <dd className="font-medium text-slate-900">
                  {[applicant.lastName, applicant.firstName, applicant.middleName].filter(Boolean).join(' ') || '—'}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Email / Телефон</dt>
                <dd className="font-medium text-slate-900">
                  {applicant.email} • {applicant.phone || '—'}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Дата рождения / Пол</dt>
                <dd className="font-medium text-slate-900">
                  {formatDate(applicant.birthDate)} • {applicant.gender ? GENDER_LABELS[applicant.gender] : '—'}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">СНИЛС</dt>
                <dd className="font-mono font-medium text-slate-900">{applicant.snils || '—'}</dd>
              </div>
              <div>
                <dt className="text-slate-500">Паспорт</dt>
                <dd className="font-medium text-slate-900">
                  {applicant.passportSeriesNumber || '—'}
                  {applicant.passportIssuedBy ? ` (${applicant.passportIssuedBy})` : ''}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Адрес</dt>
                <dd className="font-medium text-slate-900">{applicant.address || '—'}</dd>
              </div>
              <div>
                <dt className="text-slate-500">Образование (СПО)</dt>
                <dd className="font-medium text-slate-900">
                  {applicant.educationBase ? EDU_BASE_LABELS[applicant.educationBase] : '—'} •{' '}
                  {applicant.previousSchoolName || '—'}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Аттестат / Средний балл</dt>
                <dd className="font-semibold text-blue-700">
                  № {applicant.certificateNumber || '—'} • Балл:{' '}
                  {applicant.averageCertificateScore != null ? applicant.averageCertificateScore.toFixed(2) : '—'}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Форма / Основа обучения</dt>
                <dd className="font-medium text-slate-900">
                  {EDU_FORM_LABELS[summary.educationForm]} • {EDU_BASIS_LABELS[summary.educationBasis]}
                </dd>
              </div>
              <div>
                <dt className="text-slate-500">Оригинал аттестата</dt>
                <dd className="font-medium text-slate-900">{summary.originalSubmitted ? 'Отмечен абитуриентом' : 'Копия'}</dd>
              </div>
            </dl>
          </div>

          <div className="card p-6">
            <h2 className="mb-4 text-base font-semibold text-slate-900">
              Загруженные документы и OCR-данные ({documents.length})
            </h2>
            {documents.length === 0 ? (
              <p className="text-xs text-slate-500">Документы не прикреплены.</p>
            ) : (
              <div className="space-y-4">
                {documents.map((d) => (
                  <div key={d.id} className="rounded-lg border border-slate-200 p-4">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div>
                        <span className="rounded bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-700">
                          {DOC_TYPE_LABELS[d.documentType]}
                        </span>
                        <span className="ml-2 text-sm font-semibold text-slate-900">{d.fileName}</span>
                        <span className="ml-2 text-xs text-slate-400">{formatFileSize(d.fileSizeBytes)}</span>
                      </div>
                      <DocumentVerifyBadge status={d.verificationStatus} />
                    </div>

                    {d.recognizedData && (
                      <div className="mt-3 rounded-lg bg-slate-50 p-3 text-xs">
                        <div className="mb-1 flex items-center justify-between text-slate-500">
                          <span>
                            OCR ({d.recognizedData.engineUsed}) •{' '}
                            {d.recognizedData.isConfirmed ? 'Подтверждено абитуриентом' : 'Не подтверждено'}
                          </span>
                          {d.recognizedData.confidence != null && (
                            <span>Уверенность: {Math.round(d.recognizedData.confidence * 100)}%</span>
                          )}
                        </div>
                        <div className="grid gap-1 text-slate-700 sm:grid-cols-2">
                          {d.recognizedData.fields.lastName && (
                            <div>ФИО: {d.recognizedData.fields.lastName} {d.recognizedData.fields.firstName} {d.recognizedData.fields.middleName}</div>
                          )}
                          {d.recognizedData.fields.passportSeriesNumber && (
                            <div>Паспорт: {d.recognizedData.fields.passportSeriesNumber}</div>
                          )}
                          {d.recognizedData.fields.documentNumber && (
                            <div>№ документа: {d.recognizedData.fields.documentNumber}</div>
                          )}
                          {d.recognizedData.fields.calculatedAverageScore != null && (
                            <div>Распозн. ср. балл: {d.recognizedData.fields.calculatedAverageScore}</div>
                          )}
                        </div>
                      </div>
                    )}

                    <div className="mt-3 flex flex-wrap items-center gap-2">
                      <button
                        type="button"
                        onClick={() => setPreviewDoc(d)}
                        className="btn-secondary py-1 text-xs"
                      >
                        <Eye className="h-3.5 w-3.5" /> Открыть файл
                      </button>
                      <button
                        type="button"
                        onClick={() => void handleRunOcr(d.id)}
                        className="btn-secondary py-1 text-xs"
                      >
                        <FileScan className="h-3.5 w-3.5" /> Запустить OCR
                      </button>
                    </div>

                    <div className="mt-3 flex flex-wrap items-center gap-2 border-t border-slate-100 pt-3">
                      <input
                        className="input-field flex-1 py-1 text-xs"
                        placeholder="Комментарий к документу (обязателен при отклонении)"
                        value={docComments[d.id] ?? d.verificationComment ?? ''}
                        onChange={(e) =>
                          setDocComments((prev) => ({ ...prev, [d.id]: e.target.value }))
                        }
                      />
                      <button
                        type="button"
                        onClick={() => void handleVerifyDocument(d.id, 'Verified')}
                        className="inline-flex items-center gap-1 rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-emerald-700"
                      >
                        <CheckCircle2 className="h-3.5 w-3.5" /> Подтвердить
                      </button>
                      <button
                        type="button"
                        onClick={() => void handleVerifyDocument(d.id, 'Rejected')}
                        className="btn-danger py-1.5 text-xs"
                      >
                        <XCircle className="h-3.5 w-3.5" /> Отклонить
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>

        <div className="space-y-6 lg:col-span-5">
          <form onSubmit={handleStatusChange} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Решение приёмной комиссии</h2>
            <p className="text-xs text-slate-500">
              Окончательная проверка документов и смена статуса выполняются сотрудником приёмной комиссии.
            </p>
            <div>
              <label className="label-text">Новый статус заявления</label>
              <select
                className="input-field"
                value={newStatus}
                onChange={(e) => setNewStatus(e.target.value as ApplicationStatus)}
              >
                {Object.entries(STATUS_LABELS).map(([k, v]) => (
                  <option key={k} value={k}>
                    {v}
                  </option>
                ))}
              </select>
            </div>
            {newStatus === 'Enrolled' && (
              <div>
                <label className="label-text">Учебная группа (для зачисления)</label>
                <select
                  className="input-field"
                  value={selectedGroupId}
                  onChange={(e) => setSelectedGroupId(e.target.value ? Number(e.target.value) : '')}
                >
                  {groups.length === 0 ? (
                    <option value="">Нет созданных групп для специальности</option>
                  ) : (
                    groups.map((g) => (
                      <option key={g.id} value={g.id}>
                        {g.name} ({g.admissionYear} г., {g.course} курс)
                      </option>
                    ))
                  )}
                </select>
                <p className="mt-1 text-[11px] text-indigo-700">
                  При статусе «Поступил» абитуриент получит флаг «Студент» и будет привязан к выбранной группе.
                </p>
              </div>
            )}
            <div>
              <label className="label-text">Комментарий / замечание абитуриенту</label>
              <textarea
                rows={4}
                className="input-field"
                placeholder="Например: Документы проверены, требуется принести оригинал аттестата до 15 августа..."
                value={statusComment}
                onChange={(e) => setStatusComment(e.target.value)}
              />
            </div>
            <button type="submit" disabled={savingStatus} className="btn-primary w-full">
              {savingStatus ? 'Сохранение...' : 'Сохранить статус заявления'}
            </button>
          </form>

          <div className="card p-6">
            <h2 className="mb-3 text-base font-semibold text-slate-900">История статусов</h2>
            {history.length === 0 ? (
              <p className="text-xs text-slate-500">История изменений пока пуста.</p>
            ) : (
              <div className="space-y-3">
                {history.map((h) => (
                  <div key={h.id} className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs">
                    <div className="flex items-center justify-between gap-2 font-semibold text-slate-900">
                      <span>
                        {STATUS_LABELS[h.oldStatus]} → {STATUS_LABELS[h.newStatus]}
                      </span>
                      <span className="font-normal text-slate-400">{formatDateTime(h.changedAt)}</span>
                    </div>
                    <div className="mt-1 text-slate-600">{h.changedByName}</div>
                    {h.comment && <div className="mt-1 text-slate-800">{h.comment}</div>}
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </div>

      <DocumentPreviewModal document={previewDoc} onClose={() => setPreviewDoc(null)} />
    </div>
  );
}
