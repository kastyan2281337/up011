import React, { useEffect, useState } from 'react';
import { Building, CheckCircle2, Clock, Send } from 'lucide-react';
import { apiClient } from '../lib/apiClient';
import { DORMITORY_STATUS_COLORS, DORMITORY_STATUS_LABELS, formatDateTime } from '../lib/formatters';
import { ApplicantDashboard, DormitoryRequestItem } from '../types/api';

export function DormitoryPage() {
  const [dashboard, setDashboard] = useState<ApplicantDashboard | null>(null);
  const [requests, setRequests] = useState<DormitoryRequestItem[]>([]);
  const [preferredRoomType, setPreferredRoomType] = useState('Стандарт (2-3 места)');
  const [hasBenefit, setHasBenefit] = useState(false);
  const [comment, setComment] = useState('');

  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const loadAll = async () => {
    setLoading(true);
    try {
      const [dash, list] = await Promise.all([
        apiClient.get<ApplicantDashboard>('/applicants/dashboard'),
        apiClient.get<DormitoryRequestItem[]>('/dormitory/my'),
      ]);
      setDashboard(dash);
      setRequests(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки данных по общежитию.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadAll();
  }, []);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    setSubmitting(true);
    try {
      await apiClient.post<DormitoryRequestItem>('/dormitory/requests', {
        preferredRoomType,
        hasBenefit,
        comment: comment.trim() || null,
      });
      setComment('');
      setHasBenefit(false);
      setSuccess('Заявка на получение места в общежитии отправлена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось отправить заявку.');
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) {
    return <div className="py-12 text-center text-sm text-slate-500">Загрузка раздела общежития...</div>;
  }

  const hasPending = requests.some((r) => r.status === 'Pending');

  return (
    <div className="space-y-6">
      <div className="card flex flex-wrap items-center justify-between gap-4 p-6">
        <div className="flex items-start gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
            <Building className="h-5 w-5" />
          </div>
          <div>
            <h1 className="text-xl font-bold text-slate-900">Общежитие</h1>
            <p className="text-xs text-slate-500">
              Подача заявления на получение места в общежитии и отслеживание статуса заселения.
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2 text-xs">
          <span
            className={`rounded-full border px-3 py-1 font-medium ${
              dashboard?.isStudent
                ? 'border-indigo-200 bg-indigo-50 text-indigo-700'
                : 'border-slate-200 bg-slate-100 text-slate-600'
            }`}
          >
            {dashboard?.isStudent ? 'Зачислен (Студент)' : 'Статус: Абитуриент'}
          </span>
          <span
            className={`rounded-full border px-3 py-1 font-medium ${
              dashboard?.livesInDormitory
                ? 'border-emerald-200 bg-emerald-50 text-emerald-700'
                : 'border-slate-200 bg-slate-100 text-slate-600'
            }`}
          >
            {dashboard?.livesInDormitory ? 'Проживает в общежитии' : 'Не заселён в общежитие'}
          </span>
        </div>
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      <div className="grid gap-6 lg:grid-cols-12">
        <form onSubmit={handleSubmit} className="card space-y-4 p-6 lg:col-span-5">
          <h2 className="text-base font-semibold text-slate-900">Форма заявки на место в общежитии</h2>
          {!dashboard?.isStudent && (
            <p className="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-800">
              Вы можете подать предварительную заявку уже сейчас. Фактическое заселение (флаг проживания)
              активируется после зачисления в студенты (<code>IsStudent = true</code>).
            </p>
          )}

          <div>
            <label className="label-text">Предпочитаемый тип размещения</label>
            <select
              className="input-field"
              value={preferredRoomType}
              onChange={(e) => setPreferredRoomType(e.target.value)}
              disabled={hasPending}
            >
              <option value="Стандарт (2-3 места)">Стандарт (2–3 места)</option>
              <option value="Повышенной комфортности (2 места)">Повышенной комфортности (2 места)</option>
              <option value="Секционный блок">Секционный блок</option>
            </select>
          </div>

          <label className="flex items-center gap-2 text-xs text-slate-700">
            <input
              type="checkbox"
              checked={hasBenefit}
              onChange={(e) => setHasBenefit(e.target.checked)}
              disabled={hasPending}
            />
            Имею право на первоочередное / льготное заселение
          </label>

          <div>
            <label className="label-text">Дополнительная информация / пожелания</label>
            <textarea
              rows={3}
              className="input-field"
              disabled={hasPending}
              placeholder="Например: иногородний, укажите город или пожелания по заселению..."
              value={comment}
              onChange={(e) => setComment(e.target.value)}
            />
          </div>

          <button type="submit" disabled={submitting || hasPending} className="btn-primary w-full">
            <Send className="h-4 w-4" />
            {hasPending ? 'Заявка уже на рассмотрении' : submitting ? 'Отправка...' : 'Подать заявку на общежитие'}
          </button>
        </form>

        <div className="card space-y-4 p-6 lg:col-span-7">
          <h2 className="text-base font-semibold text-slate-900">Мои заявки на общежитие</h2>
          {requests.length === 0 ? (
            <div className="py-10 text-center text-sm text-slate-500">
              Вы ещё не подавали заявок на получение места в общежитии.
            </div>
          ) : (
            <div className="space-y-3">
              {requests.map((r) => (
                <div key={r.id} className="rounded-lg border border-slate-200 p-4 text-xs">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2 font-semibold text-slate-900">
                      {r.status === 'Approved' ? (
                        <CheckCircle2 className="h-4 w-4 text-emerald-600" />
                      ) : (
                        <Clock className="h-4 w-4 text-blue-600" />
                      )}
                      <span>Заявка №{r.id} • {r.preferredRoomType}</span>
                    </div>
                    <span className={`rounded-full border px-2.5 py-0.5 font-medium ${DORMITORY_STATUS_COLORS[r.status]}`}>
                      {DORMITORY_STATUS_LABELS[r.status]}
                    </span>
                  </div>
                  <div className="mt-2 text-slate-500">
                    Подана: {formatDateTime(r.createdAt)} {r.hasBenefit ? '• Льготная категория' : ''}
                  </div>
                  {r.comment && <div className="mt-2 text-slate-700">{r.comment}</div>}
                  {r.reviewComment && (
                    <div className="mt-2 rounded bg-slate-50 px-3 py-2 text-slate-800">
                      <span className="font-semibold">Ответ комиссии:</span> {r.reviewComment}
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
