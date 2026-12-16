import { useEffect, useState } from 'react';
import { Award, Building, ChevronLeft, ChevronRight, Eye, GraduationCap, Search } from 'lucide-react';
import { EnrollmentBadge, StatusBadge } from '../components/StatusBadge';
import { apiClient } from '../lib/apiClient';
import {
  DORMITORY_STATUS_COLORS,
  DORMITORY_STATUS_LABELS,
  EDU_BASIS_LABELS,
  ENROLLMENT_STATUS_LABELS,
  STATUS_LABELS,
  formatDateTime,
} from '../lib/formatters';
import { Link } from '../lib/router';
import {
  AdminStats,
  ApplicationEnrollmentItem,
  ApplicationListItem,
  ApplicationStatus,
  CompetitiveRankingItem,
  DormitoryRequestItem,
  EnrollmentStatus,
  PagedResult,
  StudentGroup,
  StudentListItem,
  StudyProgram,
} from '../types/api';

export function OfficerDashboardPage() {
  const [tab, setTab] = useState<'applications' | 'enrollments' | 'dormitory' | 'ranking'>('applications');
  const [stats, setStats] = useState<AdminStats | null>(null);
  const [programs, setPrograms] = useState<StudyProgram[]>([]);
  const [groups, setGroups] = useState<StudentGroup[]>([]);
  const [enrollments, setEnrollments] = useState<ApplicationEnrollmentItem[]>([]);
  const [dormRequests, setDormRequests] = useState<DormitoryRequestItem[]>([]);
  const [students, setStudents] = useState<StudentListItem[]>([]);
  const [candidates, setCandidates] = useState<StudentListItem[]>([]);
  const [enrollTarget, setEnrollTarget] = useState({ applicantId: 0, groupId: 0, comment: '' });
  const [enrollSuccess, setEnrollSuccess] = useState<string | null>(null);
  const [dormOnlyFilter, setDormOnlyFilter] = useState(false);
  const [enrollmentGroupChoice, setEnrollmentGroupChoice] = useState<Record<number, number>>({});
  const [paged, setPaged] = useState<PagedResult<ApplicationListItem> | null>(null);
  const [ranking, setRanking] = useState<CompetitiveRankingItem[]>([]);

  const [search, setSearch] = useState('');
  const [programId, setProgramId] = useState('');
  const [status, setStatus] = useState('');
  const [sortBy, setSortBy] = useState('createdAt');
  const [sortDir, setSortDir] = useState('desc');
  const [page, setPage] = useState(1);
  const [rankingProgramId, setRankingProgramId] = useState('');
  const [originalOnly, setOriginalOnly] = useState(false);

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadApplications = async () => {
    setLoading(true);
    setError(null);
    try {
      const res = await apiClient.get<PagedResult<ApplicationListItem>>('/applications', {
        search,
        programId,
        status,
        sortBy,
        sortDir,
        page,
        pageSize: 10,
      });
      setPaged(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки заявлений.');
    } finally {
      setLoading(false);
    }
  };

  const loadEnrollments = async () => {
    try {
      const [list, cand] = await Promise.all([
        apiClient.get<ApplicationEnrollmentItem[]>('/applications/enrollments'),
        apiClient.get<StudentListItem[]>('/students/candidates'),
      ]);
      setEnrollments(list);
      setCandidates(cand);
      setEnrollTarget((prev) => ({
        applicantId: prev.applicantId || cand[0]?.id || 0,
        groupId: prev.groupId || groups[0]?.id || 0,
        comment: prev.comment,
      }));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки таблицы зачислений.');
    }
  };

  const handleDirectGroupEnroll = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!enrollTarget.applicantId || !enrollTarget.groupId) return;
    setError(null);
    setEnrollSuccess(null);
    try {
      const enrolled = await apiClient.post<StudentListItem>(`/groups/${enrollTarget.groupId}/enroll`, {
        applicantId: enrollTarget.applicantId,
        comment: enrollTarget.comment || undefined,
      });
      setEnrollSuccess(`Студент ${enrolled.fullName} зачислен в группу ${enrolled.groupName ?? ''}.`);
      setEnrollTarget((prev) => ({ ...prev, comment: '' }));
      await Promise.all([
        loadEnrollments(),
        loadApplications(),
        apiClient.get<StudentGroup[]>('/groups').then(setGroups),
        apiClient.get<AdminStats>('/admin/stats').then(setStats),
      ]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось зачислить студента в группу.');
    }
  };

  const loadDormitoryData = async (dormOnly = dormOnlyFilter) => {
    try {
      const [reqs, studs] = await Promise.all([
        apiClient.get<DormitoryRequestItem[]>('/dormitory/requests'),
        apiClient.get<StudentListItem[]>(dormOnly ? '/students/dormitory' : '/students'),
      ]);
      setDormRequests(reqs);
      setStudents(studs);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки данных по общежитию и студентам.');
    }
  };

  useEffect(() => {
    apiClient.get<AdminStats>('/admin/stats').then(setStats).catch(() => {});
    apiClient.get<StudyProgram[]>('/programs', { includeInactive: true }).then(setPrograms).catch(() => {});
    apiClient.get<StudentGroup[]>('/groups').then(setGroups).catch(() => {});
  }, []);

  useEffect(() => {
    void loadApplications();
  }, [programId, status, sortBy, sortDir, page]);

  useEffect(() => {
    if (tab === 'enrollments') {
      void loadEnrollments();
    }
    if (tab === 'dormitory') {
      void loadDormitoryData(dormOnlyFilter);
    }
    if (tab === 'ranking') {
      apiClient
        .get<CompetitiveRankingItem[]>('/applications/ranking', {
          programId: rankingProgramId,
          originalOnly: originalOnly ? 'true' : undefined,
        })
        .then(setRanking)
        .catch((err: Error) => setError(err.message));
    }
  }, [tab, rankingProgramId, originalOnly]);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Панель приёмной комиссии</h1>
          <p className="text-sm text-slate-500">
            Проверка заявлений, документов, OCR-полей, смена статусов и контроль конкурсного рейтинга СПО.
          </p>
        </div>
        <div className="inline-flex rounded-lg border border-slate-200 bg-white p-1">
          <button
            type="button"
            onClick={() => setTab('applications')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'applications' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Все заявления
          </button>
          <button
            type="button"
            onClick={() => setTab('enrollments')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'enrollments' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Статусы и группы
          </button>
          <button
            type="button"
            onClick={() => setTab('dormitory')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'dormitory' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Общежитие и студенты
          </button>
          <button
            type="button"
            onClick={() => setTab('ranking')}
            className={`rounded-md px-3 py-1.5 text-xs font-medium ${
              tab === 'ranking' ? 'bg-blue-600 text-white' : 'text-slate-600 hover:bg-slate-100'
            }`}
          >
            Конкурсный рейтинг
          </button>
        </div>
      </div>

      {stats && (
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <div className="card p-4">
            <div className="text-xs text-slate-500">Всего заявлений</div>
            <div className="mt-1 text-2xl font-bold text-slate-900">{stats.totalApplications}</div>
          </div>
          <div className="card p-4">
            <div className="text-xs text-slate-500">Новых (Отправлено)</div>
            <div className="mt-1 text-2xl font-bold text-sky-700">{stats.submittedApplications}</div>
          </div>
          <div className="card p-4">
            <div className="text-xs text-slate-500">На проверке</div>
            <div className="mt-1 text-2xl font-bold text-blue-700">{stats.underReviewApplications}</div>
          </div>
          <div className="card p-4">
            <div className="text-xs text-slate-500">Требуют исправлений</div>
            <div className="mt-1 text-2xl font-bold text-amber-700">{stats.needsCorrectionApplications}</div>
          </div>
          <div className="card p-4">
            <div className="text-xs text-slate-500">Принято</div>
            <div className="mt-1 text-2xl font-bold text-emerald-700">{stats.acceptedApplications}</div>
          </div>
        </div>
      )}

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}

      {tab === 'applications' ? (
        <div className="card p-5 space-y-4">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
            <div className="lg:col-span-2">
              <label className="label-text">Поиск (ФИО, email, СНИЛС, специальность)</label>
              <div className="flex gap-1.5">
                <input
                  className="input-field"
                  placeholder="Иванов, 09.02.07..."
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      setPage(1);
                      void loadApplications();
                    }
                  }}
                />
                <button
                  type="button"
                  onClick={() => {
                    setPage(1);
                    void loadApplications();
                  }}
                  className="btn-secondary px-3"
                >
                  <Search className="h-4 w-4" />
                </button>
              </div>
            </div>

            <div>
              <label className="label-text">Специальность</label>
              <select
                className="input-field"
                value={programId}
                onChange={(e) => {
                  setPage(1);
                  setProgramId(e.target.value);
                }}
              >
                <option value="">Все</option>
                {programs.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code} — {p.name}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="label-text">Статус</label>
              <select
                className="input-field"
                value={status}
                onChange={(e) => {
                  setPage(1);
                  setStatus(e.target.value as '' | ApplicationStatus);
                }}
              >
                <option value="">Все статусы</option>
                {Object.entries(STATUS_LABELS).map(([k, v]) => (
                  <option key={k} value={k}>
                    {v}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="label-text">Сортировка</label>
              <div className="flex gap-1.5">
                <select
                  className="input-field"
                  value={sortBy}
                  onChange={(e) => setSortBy(e.target.value)}
                >
                  <option value="createdAt">Дата создания</option>
                  <option value="submittedAt">Дата подачи</option>
                  <option value="applicantName">ФИО</option>
                  <option value="score">Средний балл</option>
                  <option value="status">Статус</option>
                </select>
                <button
                  type="button"
                  onClick={() => setSortDir((d) => (d === 'desc' ? 'asc' : 'desc'))}
                  className="btn-secondary px-2.5 text-xs"
                  title="Направление сортировки"
                >
                  {sortDir === 'desc' ? '↓' : '↑'}
                </button>
              </div>
            </div>
          </div>

          {loading ? (
            <div className="py-10 text-center text-sm text-slate-500">Загрузка списка заявлений...</div>
          ) : (
            <>
              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <thead>
                    <tr className="border-b border-slate-200 text-slate-500">
                      <th className="py-2.5 pr-3">ФИО абитуриента</th>
                      <th className="py-2.5 pr-3">Дата подачи</th>
                      <th className="py-2.5 pr-3">Специальность</th>
                      <th className="py-2.5 pr-3">Ср. балл / Ориг.</th>
                      <th className="py-2.5 pr-3">Статус</th>
                      <th className="py-2.5 pr-3">Док.</th>
                      <th className="py-2.5 text-right">Действие</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {paged?.items.map((a) => (
                      <tr key={a.id} className="hover:bg-slate-50/70">
                        <td className="py-3 pr-3">
                          <div className="flex flex-wrap items-center gap-1.5 font-semibold text-slate-900">
                            <span>{a.applicantFullName}</span>
                            {a.isStudent && (
                              <span className="rounded-full bg-indigo-50 px-2 py-0.5 text-[10px] font-medium text-indigo-700">
                                Студент
                              </span>
                            )}
                          </div>
                          <div className="text-[11px] text-slate-500">
                            {a.applicantEmail} {a.snils ? `• ${a.snils}` : ''}
                          </div>
                        </td>
                        <td className="py-3 pr-3 text-slate-600">
                          {formatDateTime(a.submittedAt || a.createdAt)}
                        </td>
                        <td className="py-3 pr-3">
                          <div className="font-medium text-slate-900">
                            {a.programCode} {a.programName}
                          </div>
                          <div className="text-[11px] text-slate-500">
                            {a.organizationShortName} • Приоритет {a.priority} • {EDU_BASIS_LABELS[a.educationBasis]}
                          </div>
                        </td>
                        <td className="py-3 pr-3">
                          <span className="font-semibold text-blue-700">
                            {a.averageCertificateScore != null ? a.averageCertificateScore.toFixed(2) : '—'}
                          </span>
                          <span className="ml-1.5 text-slate-500">
                            {a.originalSubmitted ? '(ориг.)' : ''}
                          </span>
                        </td>
                        <td className="py-3 pr-3">
                          <div className="flex flex-col gap-1">
                            <StatusBadge status={a.status} />
                            {a.groupName && (
                              <span className="text-[11px] font-medium text-indigo-700">Группа: {a.groupName}</span>
                            )}
                          </div>
                        </td>
                        <td className="py-3 pr-3 font-medium text-slate-700">{a.documentsCount}</td>
                        <td className="py-3 text-right">
                          <Link
                            to={`/officer/applications/${a.id}`}
                            className="btn-secondary inline-flex py-1 text-xs"
                          >
                            <Eye className="h-3.5 w-3.5" />
                            Просмотр
                          </Link>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {paged && paged.items.length === 0 && (
                  <p className="py-8 text-center text-sm text-slate-500">Заявления не найдены.</p>
                )}
              </div>

              {paged && paged.totalPages > 1 && (
                <div className="flex items-center justify-between border-t border-slate-100 pt-3 text-xs text-slate-600">
                  <span>
                    Показано {paged.items.length} из {paged.totalCount} (стр. {paged.page} из {paged.totalPages})
                  </span>
                  <div className="flex gap-2">
                    <button
                      type="button"
                      disabled={page <= 1}
                      onClick={() => setPage((p) => Math.max(1, p - 1))}
                      className="btn-secondary py-1 text-xs"
                    >
                      <ChevronLeft className="h-3.5 w-3.5" /> Назад
                    </button>
                    <button
                      type="button"
                      disabled={page >= paged.totalPages}
                      onClick={() => setPage((p) => p + 1)}
                      className="btn-secondary py-1 text-xs"
                    >
                      Вперёд <ChevronRight className="h-3.5 w-3.5" />
                    </button>
                  </div>
                </div>
              )}
            </>
          )}
        </div>
      ) : tab === 'enrollments' ? (
        <div className="space-y-4">
          <form onSubmit={handleDirectGroupEnroll} className="card space-y-3 p-5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-sm font-semibold text-slate-900">Прямое зачисление / перевод студента в учебную группу</h2>
              <span className="text-xs text-slate-500">Автоматически присваивает статус «Студент» и привязывает группу</span>
            </div>
            {enrollSuccess && (
              <div className="rounded border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs text-emerald-700">
                {enrollSuccess}
              </div>
            )}
            <div className="grid gap-3 sm:grid-cols-4">
              <select
                required
                className="input-field sm:col-span-2"
                value={enrollTarget.applicantId || ''}
                onChange={(e) => setEnrollTarget({ ...enrollTarget, applicantId: Number(e.target.value) })}
              >
                <option value="">Выберите абитуриента или студента...</option>
                {candidates.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.fullName} ({c.isStudent ? `Студент, гр. ${c.groupName ?? 'нет'}` : 'Абитуриент'})
                  </option>
                ))}
              </select>
              <select
                required
                className="input-field"
                value={enrollTarget.groupId || ''}
                onChange={(e) => setEnrollTarget({ ...enrollTarget, groupId: Number(e.target.value) })}
              >
                <option value="">Выберите группу...</option>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>
                    {g.name} — {g.subjectCode} ({g.course} курс)
                  </option>
                ))}
              </select>
              <button type="submit" className="btn-primary text-xs">
                Зачислить в группу
              </button>
            </div>
          </form>

          <div className="card p-6 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <GraduationCap className="h-5 w-5 text-indigo-600" />
              <h2 className="text-base font-semibold text-slate-900">
                Таблица статусов заявлений и зачисления (Подано / Принято / Отказ / Поступил)
              </h2>
            </div>
            <span className="text-xs text-slate-500">
              При переводе в статус «Поступил» абитуриент становится студентом и привязывается к группе
            </span>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Абитуриент</th>
                  <th className="py-2 pr-3">Программа</th>
                  <th className="py-2 pr-3">Статус</th>
                  <th className="py-2 pr-3">Группа (Код группы)</th>
                  <th className="py-2 text-right">Изменить решение</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {enrollments.map((e) => {
                  const matchingGroups = groups.filter((g) => g.subjectId === e.subjectId);
                  const chosenGroup =
                    enrollmentGroupChoice[e.applicationId] ?? e.groupId ?? matchingGroups[0]?.id ?? '';
                  return (
                    <tr key={e.id}>
                      <td className="py-2.5 pr-3">
                        <div className="font-semibold text-slate-900">{e.applicantFullName}</div>
                        {e.isStudent && (
                          <span className="inline-block rounded-full bg-indigo-50 px-2 py-0.5 text-[10px] font-medium text-indigo-700">
                            IsStudent = true
                          </span>
                        )}
                      </td>
                      <td className="py-2.5 pr-3">
                        <span className="font-mono text-blue-700">{e.programCode}</span> {e.programName}
                      </td>
                      <td className="py-2.5 pr-3">
                        <EnrollmentBadge status={e.status} />
                      </td>
                      <td className="py-2.5 pr-3">
                        <select
                          className="input-field py-1 text-xs"
                          value={chosenGroup}
                          onChange={(ev) =>
                            setEnrollmentGroupChoice((prev) => ({
                              ...prev,
                              [e.applicationId]: Number(ev.target.value),
                            }))
                          }
                        >
                          {matchingGroups.length === 0 ? (
                            <option value="">Нет групп</option>
                          ) : (
                            matchingGroups.map((g) => (
                              <option key={g.id} value={g.id}>
                                {g.name} ({g.course} курс)
                              </option>
                            ))
                          )}
                        </select>
                      </td>
                      <td className="py-2.5 text-right">
                        <div className="inline-flex flex-wrap justify-end gap-1">
                          {(['Submitted', 'Accepted', 'Rejected', 'Enrolled'] as EnrollmentStatus[]).map((st) => (
                            <button
                              key={st}
                              type="button"
                              onClick={async () => {
                                setError(null);
                                try {
                                  await apiClient.patch(`/applications/${e.applicationId}/enrollment`, {
                                    status: st,
                                    groupId: st === 'Enrolled' && chosenGroup ? Number(chosenGroup) : null,
                                    comment:
                                      st === 'Rejected'
                                        ? 'Отказ по решению приёмной комиссии'
                                        : st === 'Enrolled'
                                          ? 'Зачислен в учебную группу'
                                          : null,
                                  });
                                  await Promise.all([
                                    loadEnrollments(),
                                    loadApplications(),
                                    apiClient.get<AdminStats>('/admin/stats').then(setStats),
                                  ]);
                                } catch (err) {
                                  setError(err instanceof Error ? err.message : 'Ошибка обновления статуса.');
                                }
                              }}
                              className={`rounded border px-2 py-1 text-[11px] font-medium ${
                                e.status === st
                                  ? 'border-blue-600 bg-blue-600 text-white'
                                  : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50'
                              }`}
                            >
                              {ENROLLMENT_STATUS_LABELS[st]}
                            </button>
                          ))}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
            {enrollments.length === 0 && (
              <p className="py-8 text-center text-sm text-slate-500">Записей о поданных заявлениях пока нет.</p>
            )}
          </div>
        </div>
        </div>
      ) : tab === 'dormitory' ? (
        <div className="space-y-6">
          <div className="card p-6 space-y-4">
            <div className="flex items-center gap-2">
              <Building className="h-5 w-5 text-blue-600" />
              <h2 className="text-base font-semibold text-slate-900">Заявки на получение места в общежитии</h2>
            </div>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead>
                  <tr className="border-b border-slate-200 text-slate-500">
                    <th className="py-2 pr-3">Студент / абитуриент</th>
                    <th className="py-2 pr-3">Размещение / Комментарий</th>
                    <th className="py-2 pr-3">Статус</th>
                    <th className="py-2 text-right">Решение</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {dormRequests.map((r) => (
                    <tr key={r.id}>
                      <td className="py-2.5 pr-3">
                        <div className="font-semibold text-slate-900">{r.applicantFullName}</div>
                        <div className="text-[11px] text-slate-500">
                          {r.isStudent ? `Студент (${r.groupName ?? 'без группы'})` : 'Абитуриент (не зачислен)'} •{' '}
                          {r.livesInDormitory ? 'Проживает' : 'Не заселён'}
                        </div>
                      </td>
                      <td className="py-2.5 pr-3">
                        <div className="font-medium text-slate-900">
                          {r.preferredRoomType} {r.hasBenefit ? '• Льгота' : ''}
                        </div>
                        {r.comment && <div className="text-[11px] text-slate-500">{r.comment}</div>}
                      </td>
                      <td className="py-2.5 pr-3">
                        <span className={`rounded-full border px-2 py-0.5 text-[11px] font-medium ${DORMITORY_STATUS_COLORS[r.status]}`}>
                          {DORMITORY_STATUS_LABELS[r.status]}
                        </span>
                      </td>
                      <td className="py-2.5 text-right">
                        <div className="inline-flex gap-1.5">
                          <button
                            type="button"
                            onClick={async () => {
                              setError(null);
                              try {
                                await apiClient.patch(`/dormitory/requests/${r.id}/status`, {
                                  status: 'Approved',
                                  setLivesInDormitory: true,
                                  reviewComment: r.isStudent
                                    ? 'Одобрено: место в общежитии предоставлено.'
                                    : 'Одобрено предварительно (заселение после зачисления в студенты).',
                                });
                                await loadDormitoryData();
                              } catch (err) {
                                setError(err instanceof Error ? err.message : 'Ошибка одобрения заявки.');
                              }
                            }}
                            className="rounded bg-emerald-600 px-2.5 py-1 text-[11px] font-medium text-white hover:bg-emerald-700"
                          >
                            Одобрить
                          </button>
                          <button
                            type="button"
                            onClick={async () => {
                              setError(null);
                              try {
                                await apiClient.patch(`/dormitory/requests/${r.id}/status`, {
                                  status: 'Rejected',
                                  setLivesInDormitory: false,
                                  reviewComment: 'Отклонено сотрудником приёмной комиссии.',
                                });
                                await loadDormitoryData();
                              } catch (err) {
                                setError(err instanceof Error ? err.message : 'Ошибка отклонения заявки.');
                              }
                            }}
                            className="btn-danger py-1 text-[11px]"
                          >
                            Отклонить
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {dormRequests.length === 0 && (
                <p className="py-6 text-center text-sm text-slate-500">Заявок на общежитие пока нет.</p>
              )}
            </div>
          </div>

          <div className="card p-6 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-base font-semibold text-slate-900">
                Реестр студентов ({students.length})
              </h2>
              <label className="flex items-center gap-2 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={dormOnlyFilter}
                  onChange={(e) => {
                    const checked = e.target.checked;
                    setDormOnlyFilter(checked);
                    void loadDormitoryData(checked);
                  }}
                />
                Только проживающие в общежитии
              </label>
            </div>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead>
                  <tr className="border-b border-slate-200 text-slate-500">
                    <th className="py-2 pr-3">ID</th>
                    <th className="py-2 pr-3">ФИО студента</th>
                    <th className="py-2 pr-3">Группа</th>
                    <th className="py-2 pr-3">Общежитие</th>
                    <th className="py-2 text-right">Управление</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {students.map((s) => (
                    <tr key={s.id}>
                      <td className="py-2.5 pr-3 font-mono">{s.id}</td>
                      <td className="py-2.5 pr-3">
                        <div className="font-semibold text-slate-900">{s.fullName}</div>
                        <div className="text-[11px] text-slate-500">{s.email}</div>
                      </td>
                      <td className="py-2.5 pr-3 font-medium text-indigo-700">{s.groupName ?? '—'}</td>
                      <td className="py-2.5 pr-3">
                        <span
                          className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${
                            s.livesInDormitory ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-600'
                          }`}
                        >
                          {s.livesInDormitory ? 'Проживает' : 'Нет'}
                        </span>
                      </td>
                      <td className="py-2.5 text-right">
                        <button
                          type="button"
                          onClick={async () => {
                            await apiClient.patch(`/students/${s.id}/dormitory`, {
                              livesInDormitory: !s.livesInDormitory,
                            });
                            await loadDormitoryData();
                          }}
                          className="btn-secondary py-1 text-[11px]"
                        >
                          {s.livesInDormitory ? 'Выселить' : 'Заселить'}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {students.length === 0 && (
                <p className="py-6 text-center text-sm text-slate-500">Студенты не найдены.</p>
              )}
            </div>
          </div>
        </div>
      ) : (
        <div className="card p-6 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <Award className="h-5 w-5 text-blue-600" />
              <h2 className="text-base font-semibold text-slate-900">Конкурсный список СПО</h2>
            </div>
            <div className="flex flex-wrap items-center gap-3">
              <label className="flex items-center gap-1.5 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={originalOnly}
                  onChange={(e) => setOriginalOnly(e.target.checked)}
                />
                Только с оригиналом аттестата
              </label>
              <select
                className="input-field max-w-xs"
                value={rankingProgramId}
                onChange={(e) => setRankingProgramId(e.target.value)}
              >
                <option value="">Все специальности</option>
                {programs.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code} — {p.name}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Место</th>
                  <th className="py-2 pr-3">Абитуриент</th>
                  <th className="py-2 pr-3">СНИЛС</th>
                  <th className="py-2 pr-3">Специальность</th>
                  <th className="py-2 pr-3">Ср. балл</th>
                  <th className="py-2 pr-3">Оригинал</th>
                  <th className="py-2 pr-3">Приор.</th>
                  <th className="py-2">Статус</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {ranking.map((r) => (
                  <tr key={r.applicationId}>
                    <td className="py-2.5 pr-3 font-semibold">{r.rank}</td>
                    <td className="py-2.5 pr-3 font-medium text-slate-900">
                      <Link to={`/officer/applications/${r.applicationId}`} className="text-blue-600 hover:underline">
                        {r.applicantDisplay}
                      </Link>
                    </td>
                    <td className="py-2.5 pr-3 font-mono">{r.snilsMasked || '—'}</td>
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
          </div>
        </div>
      )}
    </div>
  );
}
