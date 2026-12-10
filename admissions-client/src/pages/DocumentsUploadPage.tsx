import React, { useEffect, useState } from 'react';
import { Copy, Eye, FileScan, Trash2, Upload } from 'lucide-react';
import { DocumentPreviewModal } from '../components/DocumentPreviewModal';
import { DocumentVerifyBadge, StatusBadge } from '../components/StatusBadge';
import { apiClient } from '../lib/apiClient';
import { DOC_TYPE_LABELS, formatDateTime, formatFileSize } from '../lib/formatters';
import { Link, useNavigate } from '../lib/router';
import { ApplicationDetail, ApplicationListItem, DocumentItem, DocumentType } from '../types/api';

export function DocumentsUploadPage() {
  const navigate = useNavigate();

  const [applications, setApplications] = useState<ApplicationListItem[]>([]);
  const [selectedAppId, setSelectedAppId] = useState<number | ''>('');
  const [appDetail, setAppDetail] = useState<ApplicationDetail | null>(null);
  const [library, setLibrary] = useState<DocumentItem[]>([]);
  const [docType, setDocType] = useState<DocumentType>('Passport');
  const [file, setFile] = useState<File | null>(null);

  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [previewDoc, setPreviewDoc] = useState<DocumentItem | null>(null);

  const loadData = async (preferredAppId?: number) => {
    setLoading(true);
    try {
      const [apps, lib] = await Promise.all([
        apiClient.get<ApplicationListItem[]>('/applications/my'),
        apiClient.get<DocumentItem[]>('/documents/my-library'),
      ]);
      setApplications(apps);
      setLibrary(lib);

      const targetId =
        preferredAppId && apps.some((a) => a.id === preferredAppId)
          ? preferredAppId
          : apps.find((a) => a.status === 'Draft' || a.status === 'NeedsCorrection')?.id || apps[0]?.id || '';

      setSelectedAppId(targetId);
      if (targetId) {
        const detail = await apiClient.get<ApplicationDetail>(`/applications/${targetId}`);
        setAppDetail(detail);
      } else {
        setAppDetail(null);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки документов.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const handleSelectApp = async (appId: number | '') => {
    setSelectedAppId(appId);
    if (!appId) {
      setAppDetail(null);
      return;
    }
    try {
      const detail = await apiClient.get<ApplicationDetail>(`/applications/${appId}`);
      setAppDetail(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки заявления.');
    }
  };

  const handleUpload = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedAppId || !file) return;
    setError(null);
    setSuccess(null);
    setUploading(true);

    try {
      const fd = new FormData();
      fd.append('applicationId', String(selectedAppId));
      fd.append('documentType', docType);
      fd.append('file', file);

      const created = await apiClient.post<DocumentItem>('/documents/upload', fd);
      setFile(null);
      setSuccess(`Документ «${created.fileName}» загружен. Запустите OCR-проверку для автозаполнения анкеты.`);
      await loadData(selectedAppId || undefined);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось загрузить файл.');
    } finally {
      setUploading(false);
    }
  };

  const handleAttachExisting = async (sourceDocumentId: number) => {
    if (!selectedAppId) return;
    setError(null);
    setSuccess(null);
    try {
      const created = await apiClient.post<DocumentItem>('/documents/attach-existing', {
        applicationId: selectedAppId,
        sourceDocumentId,
      });
      setSuccess(`Документ «${created.fileName}» прикреплён к выбранному заявлению.`);
      await loadData(selectedAppId || undefined);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось прикрепить документ.');
    }
  };

  const handleDelete = async (docId: number) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.delete(`/documents/${docId}`);
      setSuccess('Документ удалён.');
      await loadData(selectedAppId || undefined);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось удалить документ.');
    }
  };

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка документов...</div>;

  if (applications.length === 0) {
    return (
      <div className="card mx-auto max-w-xl p-8 text-center">
        <h1 className="text-lg font-semibold text-slate-900">Сначала выберите специальность СПО</h1>
        <p className="mt-2 text-sm text-slate-500">
          Документы прикрепляются к конкретному заявлению абитуриента.
        </p>
        <Link to="/programs" className="btn-primary mt-5">
          Перейти к выбору специальности
        </Link>
      </div>
    );
  }

  const currentApp = appDetail?.summary;
  const isEditable = currentApp && (currentApp.status === 'Draft' || currentApp.status === 'NeedsCorrection');

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Загрузка и управление документами</h1>
        <p className="text-sm text-slate-500">
          Поддерживаются форматы PDF, PNG, JPG, JPEG (до 10 МБ). Паспорт и аттестат можно загрузить один раз и прикрепить к другим заявлениям.
        </p>
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      <div className="card p-5">
        <label className="label-text">Выберите заявление для работы с документами</label>
        <div className="flex flex-wrap items-center gap-3">
          <select
            className="input-field max-w-2xl"
            value={selectedAppId}
            onChange={(e) => void handleSelectApp(e.target.value ? Number(e.target.value) : '')}
          >
            {applications.map((a) => (
              <option key={a.id} value={a.id}>
                Приоритет {a.priority}: {a.programCode} — {a.programName} ({a.organizationShortName})
              </option>
            ))}
          </select>
          {currentApp && <StatusBadge status={currentApp.status} />}
        </div>
        {currentApp?.requiresMedicalCertificate && (
          <p className="mt-2 text-xs text-amber-700">
            Для выбранной специальности по правилам СПО требуется медицинская справка формы 086/у.
          </p>
        )}
      </div>

      {isEditable && (
        <div className="grid gap-6 lg:grid-cols-2">
          <form onSubmit={handleUpload} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Загрузить новый файл</h2>
            <div>
              <label className="label-text">Тип документа</label>
              <select
                className="input-field"
                value={docType}
                onChange={(e) => setDocType(e.target.value as DocumentType)}
              >
                {Object.entries(DOC_TYPE_LABELS).map(([key, label]) => (
                  <option key={key} value={key}>
                    {label}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="label-text">Файл (PDF, PNG, JPG, JPEG)</label>
              <input
                type="file"
                accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
                required
                className="block w-full rounded-lg border border-slate-300 bg-slate-50 p-2 text-xs text-slate-600 file:mr-3 file:rounded-md file:border-0 file:bg-blue-600 file:px-3 file:py-1.5 file:text-xs file:font-medium file:text-white hover:file:bg-blue-700"
                onChange={(e) => setFile(e.target.files?.[0] || null)}
              />
            </div>
            <button type="submit" disabled={uploading || !file} className="btn-primary">
              <Upload className="h-4 w-4" />
              {uploading ? 'Загрузка...' : 'Загрузить документ'}
            </button>
          </form>

          <div className="card p-6">
            <h2 className="text-base font-semibold text-slate-900">Прикрепить из ранее загруженных</h2>
            <p className="mt-1 text-xs text-slate-500">
              Чтобы не загружать паспорт или аттестат повторно для второго приоритета, выберите файл из вашей библиотеки.
            </p>
            <div className="mt-3 max-h-56 space-y-2 overflow-y-auto">
              {library.length === 0 ? (
                <p className="text-xs text-slate-400">Библиотека документов пока пуста.</p>
              ) : (
                library.map((item) => (
                  <div
                    key={item.id}
                    className="flex items-center justify-between gap-2 rounded-lg border border-slate-200 px-3 py-2 text-xs"
                  >
                    <div className="min-w-0">
                      <div className="truncate font-medium text-slate-900">
                        {DOC_TYPE_LABELS[item.documentType]}: {item.fileName}
                      </div>
                      <div className="text-slate-500">{formatFileSize(item.fileSizeBytes)}</div>
                    </div>
                    <button
                      type="button"
                      onClick={() => void handleAttachExisting(item.id)}
                      className="btn-secondary shrink-0 px-2.5 py-1 text-xs"
                    >
                      <Copy className="h-3.5 w-3.5" />
                      Прикрепить
                    </button>
                  </div>
                ))
              )}
            </div>
          </div>
        </div>
      )}

      <div className="card p-6">
        <h2 className="mb-4 text-base font-semibold text-slate-900">
          Документы заявления ({appDetail?.documents.length ?? 0})
        </h2>
        {!appDetail || appDetail.documents.length === 0 ? (
          <div className="rounded-lg border border-dashed border-slate-200 p-8 text-center text-sm text-slate-500">
            Документы ещё не прикреплены. Загрузите минимум паспорт и аттестат.
          </div>
        ) : (
          <div className="divide-y divide-slate-100">
            {appDetail.documents.map((d) => (
              <div key={d.id} className="flex flex-col justify-between gap-3 py-3.5 sm:flex-row sm:items-center">
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="rounded bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-700">
                      {DOC_TYPE_LABELS[d.documentType]}
                    </span>
                    <span className="text-sm font-semibold text-slate-900">{d.fileName}</span>
                    <DocumentVerifyBadge status={d.verificationStatus} />
                  </div>
                  <div className="mt-1 text-xs text-slate-500">
                    {formatFileSize(d.fileSizeBytes)} • Загружен {formatDateTime(d.uploadedAt)}
                    {d.recognizedData
                      ? d.recognizedData.isConfirmed
                        ? ' • OCR подтверждён'
                        : ' • OCR ожидает проверки'
                      : ' • OCR не запускался'}
                  </div>
                  {d.verificationComment && (
                    <div className="mt-1 text-xs text-red-700">
                      Замечание комиссии: {d.verificationComment}
                    </div>
                  )}
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => setPreviewDoc(d)}
                    className="btn-secondary py-1.5 text-xs"
                  >
                    <Eye className="h-3.5 w-3.5" />
                    Просмотр
                  </button>
                  <button
                    type="button"
                    onClick={() => navigate(`/applicant/ocr/${d.id}`)}
                    className="btn-primary py-1.5 text-xs"
                  >
                    <FileScan className="h-3.5 w-3.5" />
                    Распознать (OCR)
                  </button>
                  {isEditable && (
                    <button
                      type="button"
                      onClick={() => void handleDelete(d.id)}
                      className="btn-danger py-1.5 text-xs"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                      Удалить
                    </button>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      <DocumentPreviewModal document={previewDoc} onClose={() => setPreviewDoc(null)} />
    </div>
  );
}
