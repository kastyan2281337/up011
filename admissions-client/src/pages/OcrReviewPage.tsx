import React, { useEffect, useMemo, useState } from 'react';
import {
  AlertTriangle,
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Copy,
  FileScan,
  FileText,
  ListChecks,
  Plus,
  Sparkles,
  Trash2,
} from 'lucide-react';
import { apiClient } from '../lib/apiClient';
import { DOC_TYPE_LABELS } from '../lib/formatters';
import { useParams } from '../lib/router';
import {
  CertificateGrade,
  DocumentItem,
  OcrHealth,
  RecognizedData,
  RecognizedFields,
} from '../types/api';

const EMPTY_FIELDS: RecognizedFields = {
  grades: [],
};

const GENDER_LABELS: Record<string, string> = {
  Male: 'Мужской',
  Female: 'Женский',
};

const EDU_BASE_LABELS: Record<string, string> = {
  Grade9: '9 классов',
  Grade11: '11 классов',
};

function formatRuDate(iso?: string | null): string {
  if (!iso) return '';
  const m = iso.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  return m ? `${m[3]}.${m[2]}.${m[1]}` : iso;
}

function extractMetaFromRaw(rawText?: string | null): {
  subdivisionCode?: string;
  mrzLines: string[];
} {
  if (!rawText) return { mrzLines: [] };
  const codeMatch = rawText.match(/Код\s+подразделения\s*:\s*(\d{3}-\d{3})/i);
  const mrzLines = rawText
    .split('\n')
    .map((l) => l.trim())
    .filter((l) => /^MRZ\s*:/i.test(l))
    .map((l) => l.replace(/^MRZ\s*:\s*/i, '').trim());
  return {
    subdivisionCode: codeMatch?.[1],
    mrzLines,
  };
}

function FieldLabel({
  children,
  filled,
}: {
  children: React.ReactNode;
  filled?: boolean;
}) {
  return (
    <label className="label-text flex items-center justify-between gap-2">
      <span>{children}</span>
      {filled && (
        <span className="inline-flex items-center gap-0.5 text-[10px] font-medium text-emerald-600">
          <Check className="h-3 w-3" />
          заполнено
        </span>
      )}
    </label>
  );
}

function SummaryRow({ label, value }: { label: string; value?: string | number | null }) {
  const text = value !== null && value !== undefined && String(value).trim() !== '' ? String(value) : null;
  return (
    <div className="flex items-start justify-between gap-3 border-b border-slate-100 py-2 last:border-b-0">
      <span className="shrink-0 text-xs text-slate-500">{label}</span>
      {text ? (
        <span className="text-right text-xs font-medium text-slate-900">{text}</span>
      ) : (
        <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] text-slate-400">не найдено</span>
      )}
    </div>
  );
}

export function OcrReviewPage() {
  const { documentId: routeDocId } = useParams<{ documentId?: string }>();

  const [docs, setDocs] = useState<DocumentItem[]>([]);
  const [selectedDocId, setSelectedDocId] = useState<number | ''>('');
  const [health, setHealth] = useState<OcrHealth | null>(null);
  const [recognized, setRecognized] = useState<RecognizedData | null>(null);
  const [fields, setFields] = useState<RecognizedFields>(EMPTY_FIELDS);

  const [allowExternalAiConsent, setAllowExternalAiConsent] = useState(false);
  const [applyToProfile, setApplyToProfile] = useState(true);
  const [engine, setEngine] = useState<'auto' | 'hybrid' | 'paddleocr' | 'easyocr' | 'tesseract'>('auto');

  const [leftTab, setLeftTab] = useState<'summary' | 'raw'>('summary');
  const [showOtherSection, setShowOtherSection] = useState(false);
  const [copiedRaw, setCopiedRaw] = useState(false);

  const [loading, setLoading] = useState(true);
  const [runningOcr, setRunningOcr] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([
      apiClient.get<DocumentItem[]>('/documents/my-library'),
      apiClient.get<OcrHealth>('/ocr/health'),
    ])
      .then(([lib, h]) => {
        setDocs(lib);
        setHealth(h);
        const parsedRouteId = routeDocId ? Number(routeDocId) : undefined;
        const initialId =
          parsedRouteId && lib.some((d) => d.id === parsedRouteId) ? parsedRouteId : lib[0]?.id || '';
        setSelectedDocId(initialId);
        const initialDoc = lib.find((d) => d.id === initialId);
        if (initialDoc?.recognizedData) {
          setRecognized(initialDoc.recognizedData);
          setFields(initialDoc.recognizedData.fields);
        }
      })
      .catch((err: Error) => setError(err.message))
      .finally(() => setLoading(false));
  }, [routeDocId]);

  const selectedDoc = docs.find((d) => d.id === selectedDocId);
  const isCertificate = selectedDoc?.documentType === 'Certificate';

  const rawMeta = useMemo(() => extractMetaFromRaw(recognized?.extractedText), [recognized?.extractedText]);

  const handleSelectDoc = async (docId: number | '') => {
    setSelectedDocId(docId);
    setError(null);
    setSuccess(null);
    setRecognized(null);
    setFields(EMPTY_FIELDS);
    setShowOtherSection(false);
    setLeftTab('summary');
    if (!docId) return;

    try {
      const existing = await apiClient.get<RecognizedData>(`/ocr/documents/${docId}`);
      setRecognized(existing);
      setFields(existing.fields);
    } catch {
      // OCR not run yet for this document
    }
  };

  const handleRunOcr = async () => {
    if (!selectedDocId) return;
    setError(null);
    setSuccess(null);
    setRunningOcr(true);
    try {
      const res = await apiClient.post<RecognizedData>(`/ocr/documents/${selectedDocId}/recognize`, {
        engine,
        allowExternalAiConsent,
      });
      setRecognized(res);
      setFields(res.fields);
      setLeftTab('summary');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка выполнения OCR.');
    } finally {
      setRunningOcr(false);
    }
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedDocId) return;
    setError(null);
    setSuccess(null);
    setConfirming(true);
    try {
      const confirmed = await apiClient.post<RecognizedData>(`/ocr/documents/${selectedDocId}/confirm`, {
        fields,
        applyToProfile,
      });
      setRecognized(confirmed);
      setFields(confirmed.fields);
      setSuccess(
        applyToProfile
          ? 'Данные подтверждены и автоматически подставлены в вашу анкету.'
          : 'Данные распознавания подтверждены.'
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось подтвердить данные.');
    } finally {
      setConfirming(false);
    }
  };

  const handleCopyRaw = async () => {
    if (!recognized?.extractedText) return;
    try {
      await navigator.clipboard.writeText(recognized.extractedText);
      setCopiedRaw(true);
      setTimeout(() => setCopiedRaw(false), 1800);
    } catch {
      // ignore clipboard errors
    }
  };

  const updateGrade = (index: number, patch: Partial<CertificateGrade>) => {
    const next = [...(fields.grades || [])];
    next[index] = { ...next[index], ...patch };
    const avg =
      next.length > 0
        ? Number((next.reduce((sum, g) => sum + Number(g.grade || 0), 0) / next.length).toFixed(2))
        : fields.calculatedAverageScore;
    setFields({ ...fields, grades: next, calculatedAverageScore: avg });
  };

  const addGradeRow = () => {
    const next = [...(fields.grades || []), { subject: '', grade: 5 }];
    const avg = Number((next.reduce((s, g) => s + g.grade, 0) / next.length).toFixed(2));
    setFields({ ...fields, grades: next, calculatedAverageScore: avg });
  };

  const removeGradeRow = (index: number) => {
    const next = (fields.grades || []).filter((_, i) => i !== index);
    const avg =
      next.length > 0 ? Number((next.reduce((s, g) => s + g.grade, 0) / next.length).toFixed(2)) : null;
    setFields({ ...fields, grades: next, calculatedAverageScore: avg });
  };

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка модуля OCR...</div>;

  const confidencePct = recognized?.confidence != null ? Math.round(recognized.confidence * 100) : null;
  const confidenceColor =
    confidencePct == null
      ? 'bg-slate-300'
      : confidencePct >= 80
        ? 'bg-emerald-500'
        : confidencePct >= 60
          ? 'bg-blue-500'
          : 'bg-amber-500';

  const summaryItemsCount = isCertificate
    ? [
        fields.lastName,
        fields.firstName,
        fields.middleName,
        fields.institutionName,
        fields.documentNumber,
        fields.issueDate,
        fields.educationBase,
        fields.calculatedAverageScore,
      ].filter((v) => v !== null && v !== undefined && String(v).trim() !== '').length
    : [
        fields.lastName,
        fields.firstName,
        fields.middleName,
        fields.birthDate,
        fields.gender,
        fields.passportSeriesNumber,
        fields.passportIssueDate,
        fields.passportIssuedBy,
      ].filter((v) => v !== null && v !== undefined && String(v).trim() !== '').length;
  const summaryTotalCount = 8;

  const passportSection = (
    <div className="rounded-lg border border-slate-200 bg-slate-50/60 p-4 space-y-3">
      <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
        Паспортные данные
      </h3>
      <div className="grid gap-3 sm:grid-cols-2">
        <div>
          <FieldLabel filled={!!fields.passportSeriesNumber}>Серия и номер паспорта</FieldLabel>
          <input
            className="input-field bg-white font-mono"
            placeholder="4510 123456"
            value={fields.passportSeriesNumber || ''}
            onChange={(e) => setFields({ ...fields, passportSeriesNumber: e.target.value || null })}
          />
        </div>
        <div>
          <FieldLabel filled={!!fields.passportIssueDate}>Дата выдачи паспорта</FieldLabel>
          <input
            type="date"
            className="input-field bg-white"
            value={fields.passportIssueDate || ''}
            onChange={(e) => setFields({ ...fields, passportIssueDate: e.target.value || null })}
          />
        </div>
      </div>
      <div>
        <FieldLabel filled={!!fields.passportIssuedBy}>Кем выдан паспорт</FieldLabel>
        <input
          className="input-field bg-white"
          placeholder="Отделом УФМС России..."
          value={fields.passportIssuedBy || ''}
          onChange={(e) => setFields({ ...fields, passportIssuedBy: e.target.value || null })}
        />
      </div>
    </div>
  );

  const certificateSection = (
    <div className="rounded-lg border border-slate-200 bg-slate-50/60 p-4 space-y-3">
      <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
        Аттестат / документ об образовании
      </h3>
      <div className="grid gap-3 sm:grid-cols-3">
        <div className="sm:col-span-2">
          <FieldLabel filled={!!fields.institutionName}>Учебное заведение</FieldLabel>
          <input
            className="input-field bg-white"
            placeholder="МБОУ СОШ..."
            value={fields.institutionName || ''}
            onChange={(e) => setFields({ ...fields, institutionName: e.target.value || null })}
          />
        </div>
        <div>
          <FieldLabel filled={!!fields.documentNumber}>Номер документа</FieldLabel>
          <input
            className="input-field bg-white font-mono"
            placeholder="14 цифр"
            value={fields.documentNumber || ''}
            onChange={(e) => setFields({ ...fields, documentNumber: e.target.value || null })}
          />
        </div>
      </div>

      <div className="grid gap-3 sm:grid-cols-3">
        <div>
          <FieldLabel filled={!!fields.issueDate}>Дата выдачи</FieldLabel>
          <input
            type="date"
            className="input-field bg-white"
            value={fields.issueDate || ''}
            onChange={(e) => setFields({ ...fields, issueDate: e.target.value || null })}
          />
        </div>
        <div>
          <FieldLabel filled={!!fields.educationBase}>База образования</FieldLabel>
          <select
            className="input-field bg-white"
            value={fields.educationBase || ''}
            onChange={(e) => setFields({ ...fields, educationBase: e.target.value || null })}
          >
            <option value="">Не определена</option>
            <option value="Grade9">9 классов</option>
            <option value="Grade11">11 классов</option>
          </select>
        </div>
        <div>
          <FieldLabel filled={fields.calculatedAverageScore != null}>Средний балл</FieldLabel>
          <input
            type="number"
            step="0.01"
            min="2.00"
            max="5.00"
            className="input-field bg-white"
            value={fields.calculatedAverageScore ?? ''}
            onChange={(e) =>
              setFields({
                ...fields,
                calculatedAverageScore: e.target.value ? Number(e.target.value) : null,
              })
            }
          />
        </div>
      </div>

      <div className="rounded-lg border border-slate-200 bg-white p-3">
        <div className="mb-2 flex items-center justify-between gap-2">
          <span className="text-xs font-semibold text-slate-800">
            Оценки аттестата ({fields.grades?.length || 0})
          </span>
          <button type="button" onClick={addGradeRow} className="btn-secondary px-2.5 py-1 text-xs">
            <Plus className="h-3.5 w-3.5" /> Добавить предмет
          </button>
        </div>
        {(fields.grades || []).length === 0 ? (
          <p className="text-xs text-slate-400">
            Оценки не распознаны. При необходимости добавьте предметы вручную.
          </p>
        ) : (
          <div className="max-h-48 space-y-1.5 overflow-y-auto pr-1">
            {fields.grades.map((g, idx) => (
              <div key={idx} className="flex items-center gap-2">
                <input
                  className="input-field py-1.5 text-xs"
                  placeholder="Название предмета"
                  value={g.subject}
                  onChange={(e) => updateGrade(idx, { subject: e.target.value })}
                />
                <select
                  className="input-field w-20 py-1.5 text-xs font-medium"
                  value={g.grade}
                  onChange={(e) => updateGrade(idx, { grade: Number(e.target.value) })}
                >
                  <option value={5}>5</option>
                  <option value={4}>4</option>
                  <option value={3}>3</option>
                </select>
                <button
                  type="button"
                  onClick={() => removeGradeRow(idx)}
                  className="rounded p-1.5 text-slate-400 hover:bg-red-50 hover:text-red-600"
                  title="Удалить предмет"
                >
                  <Trash2 className="h-4 w-4" />
                </button>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );

  return (
    <div className="space-y-5">
      {/* Header */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Проверка распознанных данных</h1>
          <p className="text-sm text-slate-500">
            Проверьте извлечённые поля и при необходимости исправьте их перед сохранением в анкету.
          </p>
        </div>
        {health && (
          <div className="flex flex-wrap items-center gap-1.5 text-[11px]">
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.paddleOcrAvailable && health.easyOcrAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-slate-200 bg-slate-100 text-slate-600'
              }`}
            >
              Гибрид: {health.paddleOcrAvailable && health.easyOcrAvailable ? 'готов' : 'не готов'}
            </span>
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.easyOcrAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-slate-200 bg-slate-100 text-slate-600'
              }`}
            >
              EasyOCR
            </span>
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.tesseractAvailable && health.russianLanguagePackAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-amber-200 bg-amber-50 text-amber-800'
              }`}
            >
              Tesseract {health.tesseractAvailable && health.russianLanguagePackAvailable ? '(rus)' : '(нет rus)'}
            </span>
          </div>
        )}
      </div>

      {health && !health.tesseractAvailable && !health.paddleOcrAvailable && !health.easyOcrAvailable && (
        <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-xs text-amber-900">
          <div className="flex items-start gap-2.5">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />
            <div className="space-y-1">
              <div className="font-semibold">{health.diagnosticMessage}</div>
              <pre className="whitespace-pre-wrap font-sans text-amber-800">{health.installInstructions}</pre>
            </div>
          </div>
        </div>
      )}

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">
          {success}
        </div>
      )}

      {docs.length === 0 ? (
        <div className="card p-8 text-center text-sm text-slate-500">
          У вас ещё нет загруженных документов. Сначала загрузите паспорт или аттестат на странице «Документы».
        </div>
      ) : (
        <>
          {/* Controls bar */}
          <div className="card space-y-3 p-4">
            <div className="flex flex-col gap-3 lg:flex-row lg:items-end">
              <div className="flex-1">
                <label className="label-text">Документ</label>
                <select
                  className="input-field"
                  value={selectedDocId}
                  onChange={(e) => void handleSelectDoc(e.target.value ? Number(e.target.value) : '')}
                >
                  {docs.map((d) => (
                    <option key={d.id} value={d.id}>
                      {DOC_TYPE_LABELS[d.documentType]} — {d.fileName}
                    </option>
                  ))}
                </select>
              </div>
              <div className="w-full lg:w-72">
                <label className="label-text">Движок OCR</label>
                <select
                  className="input-field"
                  value={engine}
                  onChange={(e) => setEngine(e.target.value as typeof engine)}
                >
                  <option value="auto">Авто — Гибрид (PP-OCRv6 + EasyOCR)</option>
                  <option value="hybrid">Гибрид (офлайн, рекомендуемый)</option>
                  <option value="easyocr">EasyOCR (ru, красный канал)</option>
                  <option value="paddleocr">PaddleOCR / RapidOCR</option>
                  <option value="tesseract">Tesseract OCR</option>
                </select>
              </div>
              <button
                type="button"
                disabled={runningOcr || !selectedDocId}
                onClick={() => void handleRunOcr()}
                className="btn-primary shrink-0 lg:px-5"
              >
                <FileScan className="h-4 w-4" />
                {runningOcr ? 'Распознавание...' : 'Запустить распознавание'}
              </button>
            </div>

            {health?.externalOpenAiConfigured && (
              <label className="inline-flex items-center gap-2 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={allowExternalAiConsent}
                  onChange={(e) => setAllowExternalAiConsent(e.target.checked)}
                />
                <Sparkles className="h-3.5 w-3.5 text-blue-600" />
                Я даю явное согласие на дополнительное структурирование текста через внешний OpenAI API
              </label>
            )}
          </div>

          {recognized?.warningMessage && (
            <div className="rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-xs text-amber-900">
              {recognized.warningMessage}
            </div>
          )}

          {/* Main 2-column workspace */}
          <div className="grid items-start gap-5 lg:grid-cols-12">
            {/* LEFT: Clean structured summary + Raw text tab */}
            <div className="card overflow-hidden lg:col-span-5">
              {/* Tab header */}
              <div className="flex items-center justify-between border-b border-slate-200 bg-slate-50/70 px-3 pt-2">
                <div className="flex gap-1">
                  <button
                    type="button"
                    onClick={() => setLeftTab('summary')}
                    className={`inline-flex items-center gap-1.5 rounded-t-md px-3 py-2 text-xs font-medium transition-colors ${
                      leftTab === 'summary'
                        ? 'border border-b-0 border-slate-200 bg-white text-blue-700'
                        : 'text-slate-500 hover:text-slate-800'
                    }`}
                  >
                    <ListChecks className="h-3.5 w-3.5" />
                    Сводка
                  </button>
                  <button
                    type="button"
                    onClick={() => setLeftTab('raw')}
                    className={`inline-flex items-center gap-1.5 rounded-t-md px-3 py-2 text-xs font-medium transition-colors ${
                      leftTab === 'raw'
                        ? 'border border-b-0 border-slate-200 bg-white text-blue-700'
                        : 'text-slate-500 hover:text-slate-800'
                    }`}
                  >
                    <FileText className="h-3.5 w-3.5" />
                    Исходный текст
                  </button>
                </div>
                {leftTab === 'raw' && recognized?.extractedText && (
                  <button
                    type="button"
                    onClick={() => void handleCopyRaw()}
                    className="mb-1.5 inline-flex items-center gap-1 rounded px-2 py-1 text-[11px] font-medium text-slate-500 hover:bg-slate-200/70 hover:text-slate-800"
                  >
                    <Copy className="h-3 w-3" />
                    {copiedRaw ? 'Скопировано' : 'Копировать'}
                  </button>
                )}
              </div>

              <div className="p-4">
                {!recognized ? (
                  <div className="py-10 text-center text-xs text-slate-400">
                    Нажмите «Запустить распознавание», чтобы увидеть извлечённые данные, или заполните поля справа вручную.
                  </div>
                ) : leftTab === 'summary' ? (
                  <div className="space-y-4">
                    {/* Confidence & Engine bar */}
                    <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 space-y-2">
                      <div className="flex items-center justify-between gap-2 text-xs">
                        <span className="font-medium text-slate-700">
                          Заполнено полей: {summaryItemsCount} из {summaryTotalCount}
                        </span>
                        {confidencePct != null && (
                          <span className="font-semibold text-slate-900">Точность: {confidencePct}%</span>
                        )}
                      </div>
                      {confidencePct != null && (
                        <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-200">
                          <div
                            className={`h-full rounded-full transition-all ${confidenceColor}`}
                            style={{ width: `${Math.min(100, Math.max(0, confidencePct))}%` }}
                          />
                        </div>
                      )}
                      <div className="truncate text-[11px] text-slate-500" title={recognized.engineUsed}>
                        Движок: {recognized.engineUsed}
                      </div>
                    </div>

                    {/* Structured Key-Value card */}
                    <div>
                      <SummaryRow label="Фамилия" value={fields.lastName} />
                      <SummaryRow label="Имя" value={fields.firstName} />
                      <SummaryRow label="Отчество" value={fields.middleName} />
                      <SummaryRow label="Дата рождения" value={formatRuDate(fields.birthDate)} />
                      <SummaryRow
                        label="Пол"
                        value={fields.gender ? GENDER_LABELS[fields.gender] || fields.gender : null}
                      />
                      {isCertificate ? (
                        <>
                          <SummaryRow label="Учебное заведение" value={fields.institutionName} />
                          <SummaryRow label="Номер документа" value={fields.documentNumber} />
                          <SummaryRow label="Дата выдачи" value={formatRuDate(fields.issueDate)} />
                          <SummaryRow
                            label="База образования"
                            value={
                              fields.educationBase
                                ? EDU_BASE_LABELS[fields.educationBase] || fields.educationBase
                                : null
                            }
                          />
                          <SummaryRow label="Средний балл" value={fields.calculatedAverageScore} />
                        </>
                      ) : (
                        <>
                          <SummaryRow label="Серия и номер" value={fields.passportSeriesNumber} />
                          <SummaryRow label="Дата выдачи" value={formatRuDate(fields.passportIssueDate)} />
                          <SummaryRow label="Кем выдан" value={fields.passportIssuedBy} />
                          {rawMeta.subdivisionCode && (
                            <SummaryRow label="Код подразделения" value={rawMeta.subdivisionCode} />
                          )}
                        </>
                      )}
                      {fields.snils && <SummaryRow label="СНИЛС" value={fields.snils} />}
                    </div>

                    {/* Technical MRZ footer when detected */}
                    {rawMeta.mrzLines.length > 0 && (
                      <div className="rounded-lg border border-blue-100 bg-blue-50/50 p-3">
                        <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-blue-700">
                          Машиночитаемая зона (MRZ)
                        </div>
                        <div className="space-y-0.5 overflow-x-auto font-mono text-[10.5px] leading-relaxed text-slate-700">
                          {rawMeta.mrzLines.map((line, i) => (
                            <div key={i} className="whitespace-nowrap">
                              {line}
                            </div>
                          ))}
                        </div>
                      </div>
                    )}
                  </div>
                ) : (
                  <textarea
                    readOnly
                    rows={18}
                    className="input-field bg-slate-50 font-mono text-xs leading-relaxed"
                    value={recognized.extractedText || 'Текст не извлечён.'}
                  />
                )}
              </div>
            </div>

            {/* RIGHT: Clean sectioned editable form */}
            <form onSubmit={handleConfirm} className="card space-y-4 p-5 lg:col-span-7">
              <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-3">
                <div>
                  <h2 className="text-base font-semibold text-slate-900">
                    {selectedDoc ? DOC_TYPE_LABELS[selectedDoc.documentType] : 'Поля документа'}
                  </h2>
                  <p className="text-xs text-slate-500">
                    Пустые поля можно заполнить вручную — система не подставляет выдуманных значений.
                  </p>
                </div>
                {recognized?.isConfirmed && (
                  <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-1 text-xs font-medium text-emerald-700">
                    <CheckCircle2 className="h-3.5 w-3.5" /> Подтверждено
                  </span>
                )}
              </div>

              {/* Section 1: Personal data */}
              <div className="rounded-lg border border-slate-200 bg-slate-50/60 p-4 space-y-3">
                <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                  Личные данные
                </h3>
                <div className="grid gap-3 sm:grid-cols-3">
                  <div>
                    <FieldLabel filled={!!fields.lastName}>Фамилия</FieldLabel>
                    <input
                      className="input-field bg-white"
                      value={fields.lastName || ''}
                      onChange={(e) => setFields({ ...fields, lastName: e.target.value || null })}
                    />
                  </div>
                  <div>
                    <FieldLabel filled={!!fields.firstName}>Имя</FieldLabel>
                    <input
                      className="input-field bg-white"
                      value={fields.firstName || ''}
                      onChange={(e) => setFields({ ...fields, firstName: e.target.value || null })}
                    />
                  </div>
                  <div>
                    <FieldLabel filled={!!fields.middleName}>Отчество</FieldLabel>
                    <input
                      className="input-field bg-white"
                      value={fields.middleName || ''}
                      onChange={(e) => setFields({ ...fields, middleName: e.target.value || null })}
                    />
                  </div>
                </div>
                <div className="grid gap-3 sm:grid-cols-3">
                  <div>
                    <FieldLabel filled={!!fields.birthDate}>Дата рождения</FieldLabel>
                    <input
                      type="date"
                      className="input-field bg-white"
                      value={fields.birthDate || ''}
                      onChange={(e) => setFields({ ...fields, birthDate: e.target.value || null })}
                    />
                  </div>
                  <div>
                    <FieldLabel filled={!!fields.gender}>Пол</FieldLabel>
                    <select
                      className="input-field bg-white"
                      value={fields.gender || ''}
                      onChange={(e) => setFields({ ...fields, gender: e.target.value || null })}
                    >
                      <option value="">Не указан</option>
                      <option value="Male">Мужской</option>
                      <option value="Female">Женский</option>
                    </select>
                  </div>
                  <div>
                    <FieldLabel filled={!!fields.snils}>СНИЛС</FieldLabel>
                    <input
                      className="input-field bg-white font-mono"
                      placeholder="123-456-789 00"
                      value={fields.snils || ''}
                      onChange={(e) => setFields({ ...fields, snils: e.target.value || null })}
                    />
                  </div>
                </div>
              </div>

              {/* Section 2: Primary section depending on document type */}
              {isCertificate ? certificateSection : passportSection}

              {/* Section 3: Secondary collapsible section (keeps screen uncluttered!) */}
              <div>
                <button
                  type="button"
                  onClick={() => setShowOtherSection((v) => !v)}
                  className="flex w-full items-center justify-between rounded-lg border border-dashed border-slate-300 px-3.5 py-2 text-xs font-medium text-slate-600 hover:bg-slate-50"
                >
                  <span>
                    {isCertificate
                      ? 'Показать паспортные данные (необязательно)'
                      : 'Показать поля аттестата и оценки (необязательно)'}
                  </span>
                  {showOtherSection ? (
                    <ChevronUp className="h-4 w-4 text-slate-400" />
                  ) : (
                    <ChevronDown className="h-4 w-4 text-slate-400" />
                  )}
                </button>
                {showOtherSection && (
                  <div className="mt-3">{isCertificate ? passportSection : certificateSection}</div>
                )}
              </div>

              {/* Footer actions */}
              <div className="flex flex-col gap-3 border-t border-slate-100 pt-4 sm:flex-row sm:items-center sm:justify-between">
                <label className="flex items-center gap-2 text-xs text-slate-700">
                  <input
                    type="checkbox"
                    checked={applyToProfile}
                    onChange={(e) => setApplyToProfile(e.target.checked)}
                  />
                  Подставить данные в анкету абитуриента
                </label>

                <button type="submit" disabled={confirming} className="btn-primary shrink-0">
                  <CheckCircle2 className="h-4 w-4" />
                  {confirming ? 'Сохранение...' : 'Подтвердить данные'}
                </button>
              </div>
            </form>
          </div>
        </>
      )}
    </div>
  );
}
