import React, { useEffect, useState } from 'react';
import { AlertTriangle, CheckCircle2, FileScan, Plus, Sparkles, Trash2 } from 'lucide-react';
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

export function OcrReviewPage() {
  const { documentId: routeDocId } = useParams<{ documentId?: string }>();

  const [docs, setDocs] = useState<DocumentItem[]>([]);
  const [selectedDocId, setSelectedDocId] = useState<number | ''>('');
  const [health, setHealth] = useState<OcrHealth | null>(null);
  const [recognized, setRecognized] = useState<RecognizedData | null>(null);
  const [fields, setFields] = useState<RecognizedFields>(EMPTY_FIELDS);

  const [allowExternalAiConsent, setAllowExternalAiConsent] = useState(false);
  const [applyToProfile, setApplyToProfile] = useState(true);
  const [engine, setEngine] = useState<'auto' | 'paddleocr' | 'easyocr' | 'tesseract'>('auto');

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

  const handleSelectDoc = async (docId: number | '') => {
    setSelectedDocId(docId);
    setError(null);
    setSuccess(null);
    setRecognized(null);
    setFields(EMPTY_FIELDS);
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

  const selectedDoc = docs.find((d) => d.id === selectedDocId);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Проверка распознанных данных (OCR / AI)</h1>
        <p className="text-sm text-slate-500">
          Распознанные поля не подставляют вымышленных значений: пустые поля необходимо заполнить или уточнить вручную перед подтверждением.
        </p>
      </div>

      {health && (
        <div className="card flex flex-wrap items-center justify-between gap-3 px-4 py-3 text-xs">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-semibold text-slate-700">Движки OCR:</span>
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.paddleOcrAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-slate-200 bg-slate-100 text-slate-600'
              }`}
            >
              PaddleOCR: {health.paddleOcrAvailable ? 'готов' : 'не установлен'}
            </span>
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.easyOcrAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-slate-200 bg-slate-100 text-slate-600'
              }`}
            >
              EasyOCR: {health.easyOcrAvailable ? 'готов' : 'не установлен'}
            </span>
            <span
              className={`rounded-full border px-2.5 py-0.5 font-medium ${
                health.tesseractAvailable && health.russianLanguagePackAvailable
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                  : 'border-amber-200 bg-amber-50 text-amber-800'
              }`}
            >
              Tesseract: {health.tesseractAvailable ? (health.russianLanguagePackAvailable ? 'готов (rus)' : 'без rus') : 'не найден'}
            </span>
          </div>
          {(!health.paddleOcrAvailable || !health.easyOcrAvailable) && (
            <span className="text-slate-500">
              Для сравнения запустите: <code>install-ocr-on-d.bat</code> (ставит <code>easyocr</code> и <code>rapidocr onnxruntime</code> на диск D:)
            </span>
          )}
        </div>
      )}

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

      {health && health.tesseractAvailable && !health.russianLanguagePackAvailable && (
        <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-xs text-amber-900">
          <div className="flex items-start gap-2.5">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />
            <div className="space-y-1">
              <div className="font-semibold">{health.diagnosticMessage}</div>
              <p className="text-amber-800">
                Сам Tesseract работает, но для распознавания русских документов (паспорт, аттестат) нужен языковой файл{' '}
                <code>rus.traineddata</code> в папке <code>C:\Program Files\Tesseract-OCR\tessdata\</code> (либо выберите Russian language при установке Tesseract).
              </p>
            </div>
          </div>
        </div>
      )}

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      {docs.length === 0 ? (
        <div className="card p-8 text-center text-sm text-slate-500">
          У вас ещё нет загруженных документов. Сначала загрузите паспорт или аттестат на странице «Документы».
        </div>
      ) : (
        <>
          <div className="card space-y-4 p-5">
            <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
              <div className="flex-1">
                <label className="label-text">Документ для распознавания и проверки</label>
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
              <div className="w-full lg:w-64">
                <label className="label-text">Движок OCR</label>
                <select
                  className="input-field"
                  value={engine}
                  onChange={(e) => setEngine(e.target.value as typeof engine)}
                >
                  <option value="auto">Авто (лучший доступный)</option>
                  <option value="paddleocr">PaddleOCR / RapidOCR</option>
                  <option value="easyocr">EasyOCR (ru+en)</option>
                  <option value="tesseract">Tesseract OCR</option>
                </select>
              </div>
              <button
                type="button"
                disabled={runningOcr || !selectedDocId}
                onClick={() => void handleRunOcr()}
                className="btn-primary shrink-0"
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

          <div className="grid gap-6 lg:grid-cols-12">
            <div className="card p-5 lg:col-span-5">
              <div className="mb-3 flex items-center justify-between">
                <h2 className="text-sm font-semibold text-slate-900">Извлечённый текст</h2>
                {recognized && (
                  <span className="rounded bg-slate-100 px-2 py-0.5 text-[11px] text-slate-600">
                    {recognized.engineUsed}
                    {recognized.confidence != null
                      ? ` • Уверенность: ${Math.round(recognized.confidence * 100)}%`
                      : ''}
                  </span>
                )}
              </div>
              <textarea
                readOnly
                rows={18}
                className="input-field font-mono text-xs"
                value={
                  recognized?.extractedText ||
                  'Нажмите «Запустить распознавание» или введите поля справа вручную.'
                }
              />
            </div>

            <form onSubmit={handleConfirm} className="card space-y-4 p-6 lg:col-span-7">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="text-base font-semibold text-slate-900">
                  Распознанные поля ({selectedDoc ? DOC_TYPE_LABELS[selectedDoc.documentType] : ''})
                </h2>
                {recognized?.isConfirmed && (
                  <span className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-medium text-emerald-700">
                    <CheckCircle2 className="h-3.5 w-3.5" /> Подтверждено
                  </span>
                )}
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className="label-text">Фамилия</label>
                  <input
                    className="input-field"
                    value={fields.lastName || ''}
                    onChange={(e) => setFields({ ...fields, lastName: e.target.value || null })}
                  />
                </div>
                <div>
                  <label className="label-text">Имя</label>
                  <input
                    className="input-field"
                    value={fields.firstName || ''}
                    onChange={(e) => setFields({ ...fields, firstName: e.target.value || null })}
                  />
                </div>
                <div>
                  <label className="label-text">Отчество</label>
                  <input
                    className="input-field"
                    value={fields.middleName || ''}
                    onChange={(e) => setFields({ ...fields, middleName: e.target.value || null })}
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className="label-text">Дата рождения</label>
                  <input
                    type="date"
                    className="input-field"
                    value={fields.birthDate || ''}
                    onChange={(e) => setFields({ ...fields, birthDate: e.target.value || null })}
                  />
                </div>
                <div>
                  <label className="label-text">Серия и номер паспорта</label>
                  <input
                    className="input-field"
                    placeholder="6524 123456"
                    value={fields.passportSeriesNumber || ''}
                    onChange={(e) =>
                      setFields({ ...fields, passportSeriesNumber: e.target.value || null })
                    }
                  />
                </div>
                <div>
                  <label className="label-text">СНИЛС</label>
                  <input
                    className="input-field"
                    placeholder="123-456-789 00"
                    value={fields.snils || ''}
                    onChange={(e) => setFields({ ...fields, snils: e.target.value || null })}
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className="label-text">Учебное заведение (из аттестата)</label>
                  <input
                    className="input-field"
                    value={fields.institutionName || ''}
                    onChange={(e) =>
                      setFields({ ...fields, institutionName: e.target.value || null })
                    }
                  />
                </div>
                <div>
                  <label className="label-text">Номер аттестата / документа</label>
                  <input
                    className="input-field"
                    value={fields.documentNumber || ''}
                    onChange={(e) =>
                      setFields({ ...fields, documentNumber: e.target.value || null })
                    }
                  />
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-3">
                <div>
                  <label className="label-text">Дата выдачи аттестата</label>
                  <input
                    type="date"
                    className="input-field"
                    value={fields.issueDate || ''}
                    onChange={(e) => setFields({ ...fields, issueDate: e.target.value || null })}
                  />
                </div>
                <div>
                  <label className="label-text">База образования</label>
                  <select
                    className="input-field"
                    value={fields.educationBase || ''}
                    onChange={(e) =>
                      setFields({ ...fields, educationBase: e.target.value || null })
                    }
                  >
                    <option value="">Не определена</option>
                    <option value="Grade9">9 классов</option>
                    <option value="Grade11">11 классов</option>
                  </select>
                </div>
                <div>
                  <label className="label-text">Средний балл аттестата</label>
                  <input
                    type="number"
                    step="0.01"
                    min="2.00"
                    max="5.00"
                    className="input-field"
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

              <div className="rounded-lg border border-slate-200 bg-slate-50 p-4">
                <div className="mb-2 flex items-center justify-between">
                  <span className="text-xs font-semibold text-slate-800">
                    Распознанные оценки аттестата ({fields.grades?.length || 0})
                  </span>
                  <button type="button" onClick={addGradeRow} className="btn-secondary py-1 text-xs">
                    <Plus className="h-3.5 w-3.5" /> Добавить предмет
                  </button>
                </div>
                {(fields.grades || []).length === 0 ? (
                  <p className="text-xs text-slate-500">Оценки не распознаны. При необходимости добавьте предметы вручную.</p>
                ) : (
                  <div className="max-h-44 space-y-2 overflow-y-auto">
                    {fields.grades.map((g, idx) => (
                      <div key={idx} className="flex items-center gap-2">
                        <input
                          className="input-field py-1 text-xs"
                          placeholder="Предмет"
                          value={g.subject}
                          onChange={(e) => updateGrade(idx, { subject: e.target.value })}
                        />
                        <select
                          className="input-field w-24 py-1 text-xs"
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
                          className="rounded p-1 text-slate-400 hover:bg-red-50 hover:text-red-600"
                        >
                          <Trash2 className="h-4 w-4" />
                        </button>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <label className="flex items-center gap-2 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={applyToProfile}
                  onChange={(e) => setApplyToProfile(e.target.checked)}
                />
                Автоматически подставить подтверждённые поля в мою анкету абитуриента
              </label>

              <div className="flex justify-end">
                <button type="submit" disabled={confirming} className="btn-primary">
                  <CheckCircle2 className="h-4 w-4" />
                  {confirming ? 'Сохранение...' : 'Подтвердить распознанные данные'}
                </button>
              </div>
            </form>
          </div>
        </>
      )}
    </div>
  );
}
