import { useEffect, useState } from 'react';
import { Award, Clock, Send, Trash2 } from 'lucide-react';
import { StatusBadge } from '../components/StatusBadge';
import { apiClient } from '../lib/apiClient';
import { EDU_BASIS_LABELS, EDU_FORM_LABELS, STATUS_LABELS, formatDateTime } from '../lib/formatters';
import { Link } from '../lib/router';
import {
  ApplicationDetail,
  ApplicationListItem,
  CompetitiveRankingItem,
  StudyProgram,
} from '../types/api';

export function ApplicationStatusPage() {
  const [tab, setTab] = useState<'my' | 'ranking'>('my');
  const [apps, setApps] = useState<ApplicationListItem[]>([]);
  const [selectedDetail, setSelectedDetail] = useState<ApplicationDetail | null>(null);
  const [programs, setPrograms] = useState<StudyProgram[]>([]);
  const [rankingProgramId, setRankingProgramId] = useState('');
  const [ranking, setRanking] = useState<CompetitiveRankingItem[]>([]);

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const loadMyApps = async () => {
    setLoading(true);
    try {
      const [list, progs] = await Promise.all([
        apiClient.get<ApplicationListItem[]>('/applications/my'),
        apiClient.get<StudyProgram[]>('/programs'),
      ]);
      setApps(list);
      setPrograms(progs);
      if (list[0]) {
        const detail = await apiClient.get<ApplicationDetail>(`/applications/${list[0].id}`);
        setSelectedDetail(detail);
      } else {
        setSelectedDetail(null);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки заявлений.');
    } finally {
      setLoading(false);
    }
  };

  const loadRanking = async (programId: string) => {
    try {
      const list = await apiClient.get<CompetitiveRankingItem[]>('/applications/ranking', {
        programId,
      });
      setRanking(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки рейтинга.');
    }
  };

  useEffect(() => {
    void loadMyApps();
  }, []);

  useEffect(() => {
    if (tab === 'ranking') {
      void loadRanking(rankingProgramId);
    }
  }, [tab, rankingProgramId]);

  const handleUpdatePriorityOrOriginal = async (
    app: ApplicationListItem,
    priority: number,
    originalSubmitted: boolean
  ) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.put(`/applications/${app.id}`, {
        priority,
        originalSubmitted,
        comment: app.comment,
      });
      setSuccess('Параметры заявления обновлены.');
      await loadMyApps();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось обновить заявление.');
    }
  };

  const handleSubmit = async (id: number) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post(`/applications/${id}/submit`);
      setSuccess('Заявление успешно отправлено в приёмную комиссию.');
      await loadMyApps();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось отправить заявление.');
    }
  };

  const handleDelete = async (id: number) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.delete(`/applications/${id}`);
      setSuccess('Черновик заявления удалён.');
      await loadMyApps();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось удалить заявление.');
    }
  };

  const selectDetail = async (id: number) => {
    try {
      const detail = await apiClient.get<ApplicationDetail>(`/applications/${id}`);
      setSelectedDetail(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки истории.');
    }
  };

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка заявлений...</div>;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Статус заявлений и конкурсный рейтинг</h1>
          <p className="text-sm text-slate-500">
            Управляйте приоритетами, отправляйте заявления и отслеживайте замечания приёмной комиссии.
          </p>
        </div>
        <div className="inline-flex rounded-lg border border-slate-200 bg-white p-1">
          <button
            type="button"
            onClick={() => setTab('my')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'my' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Мои заявления ({apps.length})
          </button>
          <button
            type="button"
            onClick={() => setTab('ranking')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'ranking' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Конкурсный рейтинг СПО
          </button>
        </div>
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      {tab === 'my' ? (
        apps.length === 0 ? (
          <div className="card p-8 text-center text-sm text-slate-500">
            Вы ещё не выбрали специальности.{' '}
            <Link to="/programs" className="font-medium text-blue-600 hover:underline">
              Перейти в каталог СПО
            </Link>
          </div>
        ) : (
          <div className="grid gap-6 lg:grid-cols-12">
            <div className="space-y-4 lg:col-span-7">
              {apps.map((app) => {
                const editable = app.status === 'Draft' || app.status === 'NeedsCorrection';
                return (
                  <div
                    key={app.id}
                    className={`card cursor-pointer p-5 transition-colors ${
                      selectedDetail?.summary.id === app.id ? 'border-blue-500 ring-1 ring-blue-500/20' : ''
                    }`}
                    onClick={() => void selectDetail(app.id)}
                  >
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="rounded bg-blue-50 px-2 py-0.5 text-xs font-semibold text-blue-700">
                            Приоритет {app.priority}
                          </span>
                          <span className="font-mono text-xs text-slate-500">{app.programCode}</span>
                        </div>
                        <h2 className="mt-1.5 text-base font-semibold text-slate-900">{app.programName}</h2>
                        <p className="text-xs text-slate-500">
                          {app.organizationShortName} • {EDU_FORM_LABELS[app.educationForm]} •{' '}
                          {EDU_BASIS_LABELS[app.educationBasis]}
                        </p>
                      </div>
                      <div className="flex flex-col items-end gap-1">
                        <StatusBadge status={app.status} />
                        {app.groupName && (
                          <span className="rounded-full border border-indigo-200 bg-indigo-50 px-2.5 py-0.5 text-[11px] font-semibold text-indigo-700">
                            Группа: {app.groupName}
                          </span>
                        )}
                      </div>
                    </div>

                    {app.comment && (
                      <div className="mt-3 rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-xs text-slate-700">
                        <span className="font-semibold">Комментарий комиссии:</span> {app.comment}
                      </div>
                    )}

                    <div
                      className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3 text-xs"
                      onClick={(e) => e.stopPropagation()}
                    >
                      <div className="flex flex-wrap items-center gap-3">
                        <label className="flex items-center gap-1.5 text-slate-600">
                          Приоритет:
                          <input
                            type="number"
                            min={1}
                            max={20}
                            disabled={!editable}
                            className="w-14 rounded border border-slate-300 px-2 py-1 text-xs"
                            value={app.priority}
                            onChange={(e) =>
                              void handleUpdatePriorityOrOriginal(
                                app,
                                Number(e.target.value) || 1,
                                app.originalSubmitted
                              )
                            }
                          />
                        </label>
                        <label className="flex items-center gap-1.5 text-slate-600">
                          <input
                            type="checkbox"
                            disabled={!editable}
                            checked={app.originalSubmitted}
                            onChange={(e) =>
                              void handleUpdatePriorityOrOriginal(app, app.priority, e.target.checked)
                            }
                          />
                          Оригинал аттестата
                        </label>
                        <span className="text-slate-500">Документов: {app.documentsCount}</span>
                      </div>

                      <div className="flex items-center gap-2">
                        {editable && (
                          <button
                            type="button"
                            onClick={() => void handleSubmit(app.id)}
                            className="btn-primary py-1.5 text-xs"
                          >
                            <Send className="h-3.5 w-3.5" />
                            {app.status === 'NeedsCorrection' ? 'Отправить повторно' : 'Отправить'}
                          </button>
                        )}
                        {app.status === 'Draft' && (
                          <button
                            type="button"
                            onClick={() => void handleDelete(app.id)}
                            className="btn-danger py-1.5 text-xs"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    </div>
                  </div>
                );
              })}
            </div>

            <div className="card p-5 lg:col-span-5">
              <h2 className="mb-3 flex items-center gap-2 text-base font-semibold text-slate-900">
                <Clock className="h-4 w-4 text-blue-600" />
                История изменения статуса
              </h2>
              {!selectedDetail ? (
                <p className="text-xs text-slate-500">Выберите заявление слева.</p>
              ) : selectedDetail.history.length === 0 ? (
                <p className="text-xs text-slate-500">
                  Заявление ещё в черновике — история появится после отправки в комиссию.
                </p>
              ) : (
                <div className="space-y-3">
                  {selectedDetail.history.map((h) => (
                    <div key={h.id} className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs">
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-semibold text-slate-900">
                          {STATUS_LABELS[h.oldStatus]} → {STATUS_LABELS[h.newStatus]}
                        </span>
                        <span className="text-slate-400">{formatDateTime(h.changedAt)}</span>
                      </div>
                      <div className="mt-1 text-slate-600">Инициатор: {h.changedByName}</div>
                      {h.comment && <div className="mt-1 text-slate-800">{h.comment}</div>}
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        )
      ) : (
        <div className="card p-6">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <Award className="h-5 w-5 text-blue-600" />
              <h2 className="text-base font-semibold text-slate-900">
                Конкурсный список СПО (оригинал аттестата → средний балл → приоритет)
              </h2>
            </div>
            <select
              className="input-field max-w-sm"
              value={rankingProgramId}
              onChange={(e) => setRankingProgramId(e.target.value)}
            >
              <option value="">Все специальности</option>
              {programs.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.code} — {p.name} ({EDU_BASIS_LABELS[p.educationBasis]})
                </option>
              ))}
            </select>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">№</th>
                  <th className="py-2 pr-3">Абитуриент</th>
                  <th className="py-2 pr-3">СНИЛС</th>
                  <th className="py-2 pr-3">Специальность</th>
                  <th className="py-2 pr-3">Средний балл</th>
                  <th className="py-2 pr-3">Оригинал</th>
                  <th className="py-2 pr-3">Приоритет</th>
                  <th className="py-2">Статус</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {ranking.map((r) => (
                  <tr key={r.applicationId} className={r.isCurrentApplicant ? 'bg-blue-50/70' : ''}>
                    <td className="py-2.5 pr-3 font-semibold text-slate-900">{r.rank}</td>
                    <td className="py-2.5 pr-3 font-medium text-slate-900">
                      {r.applicantDisplay} {r.isCurrentApplicant && '(Вы)'}
                    </td>
                    <td className="py-2.5 pr-3 font-mono text-slate-600">{r.snilsMasked || '—'}</td>
                    <td className="py-2.5 pr-3">
                      {r.programCode} {r.programName}
                    </td>
                    <td className="py-2.5 pr-3 font-semibold text-blue-700">
                      {r.averageCertificateScore.toFixed(2)}
                    </td>
                    <td className="py-2.5 pr-3">{r.originalSubmitted ? 'Да' : 'Нет'}</td>
                    <td className="py-2.5 pr-3">{r.priority}</td>
                    <td className="py-2.5">
                      <StatusBadge status={r.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {ranking.length === 0 && (
              <p className="py-6 text-center text-xs text-slate-500">Нет поданных заявлений для отображения рейтинга.</p>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
