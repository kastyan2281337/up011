import React, { useEffect, useState } from 'react';
import { Building2, Copy, GraduationCap, KeyRound, Plus, Settings, Shield, ShieldCheck, Trash2, Users } from 'lucide-react';
import { apiClient, getStoredToken } from '../lib/apiClient';
import { EDU_BASE_LABELS, EDU_BASIS_LABELS, EDU_FORM_LABELS, ROLE_LABELS, formatDateTime } from '../lib/formatters';
import {
  AdminStats,
  ApiTokenItem,
  EducationBase,
  EducationBasis,
  EducationForm,
  MasterTokenInfo,
  Organization,
  RoleTokenItem,
  StudentGroup,
  StudentListItem,
  StudyProgram,
  SubjectItem,
  SystemSettings,
  UserManagementItem,
  UserRole,
} from '../types/api';

export function AdminDashboardPage() {
  const [tab, setTab] = useState<'stats' | 'programs' | 'groups' | 'orgs' | 'users' | 'tokens' | 'settings'>('stats');
  const [stats, setStats] = useState<AdminStats | null>(null);
  const [orgs, setOrgs] = useState<Organization[]>([]);
  const [subjects, setSubjects] = useState<SubjectItem[]>([]);
  const [groups, setGroups] = useState<StudentGroup[]>([]);
  const [programs, setPrograms] = useState<StudyProgram[]>([]);
  const [users, setUsers] = useState<UserManagementItem[]>([]);
  const [roleTokens, setRoleTokens] = useState<RoleTokenItem[]>([]);
  const [apiTokens, setApiTokens] = useState<ApiTokenItem[]>([]);
  const [masterTokenInfo, setMasterTokenInfo] = useState<MasterTokenInfo | null>(null);
  const [newApiToken, setNewApiToken] = useState({ name: 'Внешнее API', role: 'Admin' as UserRole });
  const [newTokenRole, setNewTokenRole] = useState<UserRole>('Officer');
  const [settings, setSettings] = useState<SystemSettings | null>(null);

  const [newSubject, setNewSubject] = useState({ code: '', name: '' });
  const [newGroup, setNewGroup] = useState({ name: '', subjectId: 0, admissionYear: 2026, course: 1 });
  const [candidates, setCandidates] = useState<StudentListItem[]>([]);
  const [enrollForm, setEnrollForm] = useState({ applicantId: 0, groupId: 0 });

  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const [newOrg, setNewOrg] = useState({ name: '', shortName: '', city: '', address: '' });
  const [newProgram, setNewProgram] = useState({
    organizationId: 0,
    code: '',
    name: '',
    baseEducation: 'Grade9' as EducationBase,
    educationForm: 'FullTime' as EducationForm,
    educationBasis: 'Budget' as EducationBasis,
    durationMonths: 46,
    budgetSeats: 25,
    paidSeats: 15,
    requiresMedicalCertificate: false,
    description: '',
  });
  const [newEmployee, setNewEmployee] = useState({
    email: '',
    password: '',
    fullName: '',
    position: '',
    department: 'Приёмная комиссия',
    role: 'Officer' as UserRole,
  });

  const loadAll = async () => {
    try {
      const [s, o, p, u, cfg, subj, grp, rTok, aTok, mTok, cand] = await Promise.all([
        apiClient.get<AdminStats>('/admin/stats'),
        apiClient.get<Organization[]>('/organizations', { includeInactive: true }),
        apiClient.get<StudyProgram[]>('/programs', { includeInactive: true }),
        apiClient.get<UserManagementItem[]>('/admin/users'),
        apiClient.get<SystemSettings>('/admin/settings'),
        apiClient.get<SubjectItem[]>('/subjects'),
        apiClient.get<StudentGroup[]>('/groups'),
        apiClient.get<RoleTokenItem[]>('/auth/admin/role-tokens'),
        apiClient.get<ApiTokenItem[]>('/auth/api-tokens'),
        apiClient.get<MasterTokenInfo>('/auth/api-tokens/master'),
        apiClient.get<StudentListItem[]>('/students/candidates'),
      ]);
      setStats(s);
      setOrgs(o);
      setPrograms(p);
      setUsers(u);
      setSettings(cfg);
      setSubjects(subj);
      setGroups(grp);
      setRoleTokens(rTok);
      setApiTokens(aTok);
      setMasterTokenInfo(mTok);
      setCandidates(cand);
      if (!newProgram.organizationId && o[0]) {
        setNewProgram((prev) => ({ ...prev, organizationId: o[0].id }));
      }
      if (!newGroup.subjectId && subj[0]) {
        setNewGroup((prev) => ({ ...prev, subjectId: subj[0].id }));
      }
      setEnrollForm((prev) => ({
        applicantId: prev.applicantId || cand[0]?.id || 0,
        groupId: prev.groupId || grp[0]?.id || 0,
      }));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки админ-панели.');
    }
  };

  useEffect(() => {
    void loadAll();
  }, []);

  const handleCreateSubject = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post('/subjects', newSubject);
      setNewSubject({ code: '', name: '' });
      setSuccess('Специальность (Subject) добавлена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось добавить специальность.');
    }
  };

  const handleCreateGroup = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post('/groups', newGroup);
      setNewGroup((prev) => ({ ...prev, name: '' }));
      setSuccess('Учебная группа добавлена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось создать группу.');
    }
  };

  const handleDeleteGroup = async (id: number) => {
    setError(null);
    try {
      await apiClient.delete(`/groups/${id}`);
      setSuccess('Учебная группа удалена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось удалить группу.');
    }
  };

  const handleEnrollToGroup = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!enrollForm.applicantId || !enrollForm.groupId) return;
    setError(null);
    setSuccess(null);
    try {
      const enrolled = await apiClient.post<StudentListItem>(`/groups/${enrollForm.groupId}/enroll`, {
        applicantId: enrollForm.applicantId,
      });
      setSuccess(`${enrolled.fullName} зачислен(а) в группу ${enrolled.groupName ?? ''}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось зачислить в группу.');
    }
  };

  const handleIssueRoleToken = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      const issued = await apiClient.post<RoleTokenItem>('/auth/admin/role-tokens', { targetRole: newTokenRole });
      setSuccess(`Выпущен суточный токен ${issued.token} для роли ${ROLE_LABELS[issued.targetRole]}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось выпустить токен роли.');
    }
  };

  const handleCopyText = async (text: string, label: string) => {
    try {
      await navigator.clipboard.writeText(text);
      setSuccess(`${label} скопирован в буфер обмена.`);
    } catch {
      setSuccess(`${label}: ${text}`);
    }
  };

  const handleIssueApiToken = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      const issued = await apiClient.post<ApiTokenItem>('/auth/api-tokens', newApiToken);
      setSuccess(`Выпущен неистекающий API-токен ${issued.token} (роль: ${ROLE_LABELS[issued.role]}).`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось выпустить API-токен.');
    }
  };

  const handleRevokeApiToken = async (id: number) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.delete(`/auth/api-tokens/${id}`);
      setSuccess('Неистекающий API-токен отозван.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось отозвать API-токен.');
    }
  };

  const handleMakeAdmin = async (u: UserManagementItem) => {
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post(`/admin/users/${u.id}/make-admin`, {});
      setSuccess(`Пользователю ${u.email} выданы права администратора в 1 клик.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось выдать права администратора.');
    }
  };

  const handleCreateOrg = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post('/organizations', { ...newOrg, isActive: true });
      setNewOrg({ name: '', shortName: '', city: '', address: '' });
      setSuccess('Образовательная организация добавлена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось создать организацию.');
    }
  };

  const handleDeleteOrg = async (id: number) => {
    setError(null);
    try {
      await apiClient.delete(`/organizations/${id}`);
      setSuccess('Организация удалена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось удалить организацию.');
    }
  };

  const handleCreateProgram = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post('/programs', {
        ...newProgram,
        educationLevel: 'СПО',
        requiresEntranceTest: false,
        isActive: true,
      });
      setNewProgram((prev) => ({ ...prev, code: '', name: '', description: '' }));
      setSuccess('Специальность СПО добавлена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось создать специальность.');
    }
  };

  const handleToggleProgramActive = async (p: StudyProgram) => {
    setError(null);
    try {
      await apiClient.put(`/programs/${p.id}`, {
        organizationId: p.organizationId,
        name: p.name,
        code: p.code,
        educationLevel: p.educationLevel,
        baseEducation: p.baseEducation,
        educationForm: p.educationForm,
        educationBasis: p.educationBasis,
        durationMonths: p.durationMonths,
        budgetSeats: p.budgetSeats,
        paidSeats: p.paidSeats,
        requiresMedicalCertificate: p.requiresMedicalCertificate,
        requiresEntranceTest: p.requiresEntranceTest,
        description: p.description,
        isActive: !p.isActive,
      });
      setSuccess('Статус специальности обновлён.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка обновления специальности.');
    }
  };

  const handleDeleteProgram = async (id: number) => {
    setError(null);
    try {
      await apiClient.delete(`/programs/${id}`);
      setSuccess('Специальность удалена.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось удалить специальность.');
    }
  };

  const handleCreateEmployee = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    try {
      await apiClient.post('/admin/employees', newEmployee);
      setNewEmployee({
        email: '',
        password: '',
        fullName: '',
        position: '',
        department: 'Приёмная комиссия',
        role: 'Officer',
      });
      setSuccess('Учётная запись сотрудника создана.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось создать сотрудника.');
    }
  };

  const handleToggleUserActive = async (u: UserManagementItem) => {
    setError(null);
    try {
      await apiClient.put(`/admin/users/${u.id}`, {
        role: u.role,
        isActive: !u.isActive,
        fullName: u.fullName,
        position: u.position,
        department: u.department,
      });
      setSuccess('Статус пользователя обновлён.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка обновления пользователя.');
    }
  };

  const handleSaveSettings = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!settings) return;
    setError(null);
    setSuccess(null);
    try {
      const updated = await apiClient.put<SystemSettings>('/admin/settings', settings);
      setSettings(updated);
      setSuccess('Настройки приёмной кампании сохранены.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка сохранения настроек.');
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Панель администратора</h1>
        <p className="text-sm text-slate-500">
          Управление учебными организациями, специальностями СПО, сотрудниками, пользователями и настройками системы.
        </p>
      </div>

      <div className="flex flex-wrap gap-2">
        {[
          { id: 'stats', label: 'Статистика', icon: Shield },
          { id: 'programs', label: `Программы (${programs.length})`, icon: Plus },
          { id: 'groups', label: `Группы и специальности (${groups.length})`, icon: GraduationCap },
          { id: 'orgs', label: `Организации (${orgs.length})`, icon: Building2 },
          { id: 'users', label: `Пользователи (${users.length})`, icon: Users },
          { id: 'tokens', label: 'Токены и API', icon: KeyRound },
          { id: 'settings', label: 'Настройки системы', icon: Settings },
        ].map((item) => (
          <button
            key={item.id}
            type="button"
            onClick={() => setTab(item.id as typeof tab)}
            className={`inline-flex items-center gap-1.5 rounded-lg border px-3.5 py-2 text-xs font-medium ${
              tab === item.id
                ? 'border-blue-600 bg-blue-600 text-white'
                : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50'
            }`}
          >
            <item.icon className="h-3.5 w-3.5" />
            {item.label}
          </button>
        ))}
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      {tab === 'stats' && stats && (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div className="card p-5">
              <div className="text-xs text-slate-500">Абитуриентов / Студентов</div>
              <div className="mt-1 text-3xl font-bold text-slate-900">
                {stats.totalApplicants} <span className="text-lg font-semibold text-indigo-600">/ {stats.totalStudents}</span>
              </div>
            </div>
            <div className="card p-5">
              <div className="text-xs text-slate-500">Всего заявлений</div>
              <div className="mt-1 text-3xl font-bold text-slate-900">{stats.totalApplications}</div>
            </div>
            <div className="card p-5">
              <div className="text-xs text-slate-500">Зачислено (Поступил)</div>
              <div className="mt-1 text-3xl font-bold text-indigo-700">{stats.enrolledApplications}</div>
            </div>
            <div className="card p-5">
              <div className="text-xs text-slate-500">Специальностей / Групп</div>
              <div className="mt-1 text-3xl font-bold text-emerald-700">
                {stats.totalSubjects} / {stats.totalGroups}
              </div>
            </div>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div className="card p-5">
              <div className="text-xs text-slate-500">Студентов в общежитии</div>
              <div className="mt-1 text-2xl font-bold text-slate-900">{stats.totalDormitoryStudents}</div>
            </div>
            <div className="card p-5">
              <div className="text-xs text-slate-500">Заявок на общежитие на рассмотрении</div>
              <div className="mt-1 text-2xl font-bold text-blue-700">{stats.pendingDormitoryRequests}</div>
            </div>
          </div>

          <div className="card p-6">
            <h2 className="mb-4 text-base font-semibold text-slate-900">Конкурс по специальностям</h2>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead>
                  <tr className="border-b border-slate-200 text-slate-500">
                    <th className="py-2 pr-3">Код</th>
                    <th className="py-2 pr-3">Специальность</th>
                    <th className="py-2 pr-3">Бюджетных мест</th>
                    <th className="py-2 pr-3">Подано заявлений</th>
                    <th className="py-2">Принято</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {stats.byProgram.map((bp) => (
                    <tr key={bp.programId}>
                      <td className="py-2.5 pr-3 font-mono text-blue-700">{bp.code}</td>
                      <td className="py-2.5 pr-3 font-medium text-slate-900">{bp.name}</td>
                      <td className="py-2.5 pr-3">{bp.budgetSeats}</td>
                      <td className="py-2.5 pr-3 font-semibold">{bp.totalCount}</td>
                      <td className="py-2.5 font-semibold text-emerald-700">{bp.acceptedCount}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'programs' && (
        <div className="space-y-6">
          <form onSubmit={handleCreateProgram} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Добавить специальность СПО</h2>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label className="label-text">Организация *</label>
                <select
                  required
                  className="input-field"
                  value={newProgram.organizationId}
                  onChange={(e) => setNewProgram({ ...newProgram, organizationId: Number(e.target.value) })}
                >
                  {orgs.map((o) => (
                    <option key={o.id} value={o.id}>
                      {o.shortName}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="label-text">Код специальности *</label>
                <input
                  required
                  className="input-field"
                  placeholder="09.02.07"
                  value={newProgram.code}
                  onChange={(e) => setNewProgram({ ...newProgram, code: e.target.value })}
                />
              </div>
              <div className="sm:col-span-2">
                <label className="label-text">Наименование специальности *</label>
                <input
                  required
                  className="input-field"
                  value={newProgram.name}
                  onChange={(e) => setNewProgram({ ...newProgram, name: e.target.value })}
                />
              </div>
              <div>
                <label className="label-text">База</label>
                <select
                  className="input-field"
                  value={newProgram.baseEducation}
                  onChange={(e) =>
                    setNewProgram({ ...newProgram, baseEducation: e.target.value as EducationBase })
                  }
                >
                  <option value="Grade9">9 классов</option>
                  <option value="Grade11">11 классов</option>
                </select>
              </div>
              <div>
                <label className="label-text">Форма обучения</label>
                <select
                  className="input-field"
                  value={newProgram.educationForm}
                  onChange={(e) =>
                    setNewProgram({ ...newProgram, educationForm: e.target.value as EducationForm })
                  }
                >
                  <option value="FullTime">Очная</option>
                  <option value="PartTime">Очно-заочная</option>
                  <option value="Extramural">Заочная</option>
                </select>
              </div>
              <div>
                <label className="label-text">Основа</label>
                <select
                  className="input-field"
                  value={newProgram.educationBasis}
                  onChange={(e) =>
                    setNewProgram({ ...newProgram, educationBasis: e.target.value as EducationBasis })
                  }
                >
                  <option value="Budget">Бюджет</option>
                  <option value="Paid">Платное</option>
                </select>
              </div>
              <div className="grid grid-cols-2 gap-2">
                <div>
                  <label className="label-text">Бюджет мест</label>
                  <input
                    type="number"
                    className="input-field"
                    value={newProgram.budgetSeats}
                    onChange={(e) => setNewProgram({ ...newProgram, budgetSeats: Number(e.target.value) })}
                  />
                </div>
                <div>
                  <label className="label-text">Платн. мест</label>
                  <input
                    type="number"
                    className="input-field"
                    value={newProgram.paidSeats}
                    onChange={(e) => setNewProgram({ ...newProgram, paidSeats: Number(e.target.value) })}
                  />
                </div>
              </div>
            </div>
            <label className="inline-flex items-center gap-2 text-xs text-slate-700">
              <input
                type="checkbox"
                checked={newProgram.requiresMedicalCertificate}
                onChange={(e) =>
                  setNewProgram({ ...newProgram, requiresMedicalCertificate: e.target.checked })
                }
              />
              Требуется медицинская справка 086/у
            </label>
            <div>
              <button type="submit" className="btn-primary">
                <Plus className="h-4 w-4" /> Создать специальность
              </button>
            </div>
          </form>

          <div className="card overflow-x-auto p-6">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Код / Название</th>
                  <th className="py-2 pr-3">Организация</th>
                  <th className="py-2 pr-3">Параметры</th>
                  <th className="py-2 pr-3">Статус</th>
                  <th className="py-2 text-right">Управление</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {programs.map((p) => (
                  <tr key={p.id}>
                    <td className="py-3 pr-3">
                      <span className="font-mono font-semibold text-blue-700">{p.code}</span>{' '}
                      <span className="font-medium text-slate-900">{p.name}</span>
                    </td>
                    <td className="py-3 pr-3 text-slate-600">{p.organizationShortName}</td>
                    <td className="py-3 pr-3 text-slate-600">
                      {EDU_BASE_LABELS[p.baseEducation]} • {EDU_FORM_LABELS[p.educationForm]} •{' '}
                      {EDU_BASIS_LABELS[p.educationBasis]}
                    </td>
                    <td className="py-3 pr-3">
                      <span
                        className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${
                          p.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'
                        }`}
                      >
                        {p.isActive ? 'Активна' : 'Скрыта'}
                      </span>
                    </td>
                    <td className="py-3 text-right">
                      <div className="inline-flex gap-2">
                        <button
                          type="button"
                          onClick={() => void handleToggleProgramActive(p)}
                          className="btn-secondary py-1 text-xs"
                        >
                          {p.isActive ? 'Скрыть' : 'Активировать'}
                        </button>
                        <button
                          type="button"
                          onClick={() => void handleDeleteProgram(p.id)}
                          className="btn-danger py-1 text-xs"
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'groups' && (
        <div className="space-y-6">
          <form onSubmit={handleCreateSubject} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Добавить специальность (таблица Subjects)</h2>
            <div className="grid gap-3 sm:grid-cols-3">
              <input
                required
                className="input-field"
                placeholder="Код (например, 09.02.07)"
                value={newSubject.code}
                onChange={(e) => setNewSubject({ ...newSubject, code: e.target.value })}
              />
              <input
                required
                className="input-field sm:col-span-2"
                placeholder="Наименование специальности"
                value={newSubject.name}
                onChange={(e) => setNewSubject({ ...newSubject, name: e.target.value })}
              />
            </div>
            <button type="submit" className="btn-primary">
              <Plus className="h-4 w-4" /> Добавить специальность
            </button>
          </form>

          <form onSubmit={handleCreateGroup} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Создать учебную группу (таблица Groups)</h2>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label className="label-text">Название / код группы *</label>
                <input
                  required
                  className="input-field"
                  placeholder="ИСП-11"
                  value={newGroup.name}
                  onChange={(e) => setNewGroup({ ...newGroup, name: e.target.value })}
                />
              </div>
              <div>
                <label className="label-text">Специальность (FK → Subjects) *</label>
                <select
                  required
                  className="input-field"
                  value={newGroup.subjectId}
                  onChange={(e) => setNewGroup({ ...newGroup, subjectId: Number(e.target.value) })}
                >
                  {subjects.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.code} — {s.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="label-text">Год образования *</label>
                <input
                  type="number"
                  required
                  min={2000}
                  max={2100}
                  className="input-field"
                  value={newGroup.admissionYear}
                  onChange={(e) => setNewGroup({ ...newGroup, admissionYear: Number(e.target.value) })}
                />
              </div>
              <div>
                <label className="label-text">Курс *</label>
                <input
                  type="number"
                  required
                  min={1}
                  max={6}
                  className="input-field"
                  value={newGroup.course}
                  onChange={(e) => setNewGroup({ ...newGroup, course: Number(e.target.value) })}
                />
              </div>
            </div>
            <button type="submit" className="btn-primary">
              <Plus className="h-4 w-4" /> Создать группу
            </button>
          </form>

          <form onSubmit={handleEnrollToGroup} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Зачислить студента / абитуриента в группу</h2>
            <div className="grid gap-3 sm:grid-cols-3">
              <select
                required
                className="input-field"
                value={enrollForm.applicantId || ''}
                onChange={(e) => setEnrollForm({ ...enrollForm, applicantId: Number(e.target.value) })}
              >
                <option value="">Выберите абитуриента / студента...</option>
                {candidates.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.fullName} ({c.isStudent ? `Студент, гр. ${c.groupName ?? 'нет'}` : 'Абитуриент'})
                  </option>
                ))}
              </select>
              <select
                required
                className="input-field"
                value={enrollForm.groupId || ''}
                onChange={(e) => setEnrollForm({ ...enrollForm, groupId: Number(e.target.value) })}
              >
                <option value="">Выберите группу...</option>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>
                    {g.name} — {g.subjectCode} ({g.course} курс)
                  </option>
                ))}
              </select>
              <button type="submit" className="btn-primary">
                Зачислить в группу
              </button>
            </div>
          </form>

          <div className="card overflow-x-auto p-6">
            <h3 className="mb-3 text-sm font-semibold text-slate-900">Учебные группы</h3>
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Группа</th>
                  <th className="py-2 pr-3">Специальность</th>
                  <th className="py-2 pr-3">Год набора</th>
                  <th className="py-2 pr-3">Курс</th>
                  <th className="py-2 pr-3">Зачислено</th>
                  <th className="py-2 text-right">Управление</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {groups.map((g) => (
                  <tr key={g.id}>
                    <td className="py-2.5 pr-3 font-mono font-semibold text-indigo-700">{g.name}</td>
                    <td className="py-2.5 pr-3">
                      {g.subjectCode} — {g.subjectName}
                    </td>
                    <td className="py-2.5 pr-3">{g.admissionYear}</td>
                    <td className="py-2.5 pr-3">{g.course} курс</td>
                    <td className="py-2.5 pr-3 font-semibold">{g.studentsCount}</td>
                    <td className="py-2.5 text-right">
                      <button
                        type="button"
                        onClick={() => void handleDeleteGroup(g.id)}
                        className="btn-danger py-1 text-xs"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'orgs' && (
        <div className="space-y-6">
          <form onSubmit={handleCreateOrg} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Добавить образовательную организацию</h2>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <input
                required
                className="input-field sm:col-span-2"
                placeholder="Полное наименование колледжа"
                value={newOrg.name}
                onChange={(e) => setNewOrg({ ...newOrg, name: e.target.value })}
              />
              <input
                required
                className="input-field"
                placeholder="Краткое название (УПК)"
                value={newOrg.shortName}
                onChange={(e) => setNewOrg({ ...newOrg, shortName: e.target.value })}
              />
              <input
                required
                className="input-field"
                placeholder="Город"
                value={newOrg.city}
                onChange={(e) => setNewOrg({ ...newOrg, city: e.target.value })}
              />
            </div>
            <button type="submit" className="btn-primary">
              <Plus className="h-4 w-4" /> Добавить организацию
            </button>
          </form>

          <div className="card divide-y divide-slate-100 p-6">
            {orgs.map((o) => (
              <div key={o.id} className="flex items-center justify-between gap-3 py-3 text-sm">
                <div>
                  <div className="font-semibold text-slate-900">
                    {o.shortName} — {o.name}
                  </div>
                  <div className="text-xs text-slate-500">
                    {o.city} {o.address ? `• ${o.address}` : ''} • Специальностей: {o.programsCount}
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => void handleDeleteOrg(o.id)}
                  className="btn-danger py-1 text-xs"
                >
                  <Trash2 className="h-3.5 w-3.5" /> Удалить
                </button>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === 'users' && (
        <div className="space-y-6">
          <form onSubmit={handleCreateEmployee} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Создать сотрудника приёмной комиссии / администратора</h2>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
              <input
                required
                className="input-field"
                placeholder="ФИО сотрудника"
                value={newEmployee.fullName}
                onChange={(e) => setNewEmployee({ ...newEmployee, fullName: e.target.value })}
              />
              <input
                required
                type="email"
                className="input-field"
                placeholder="Email"
                value={newEmployee.email}
                onChange={(e) => setNewEmployee({ ...newEmployee, email: e.target.value })}
              />
              <input
                required
                type="password"
                minLength={6}
                className="input-field"
                placeholder="Пароль"
                value={newEmployee.password}
                onChange={(e) => setNewEmployee({ ...newEmployee, password: e.target.value })}
              />
              <input
                className="input-field"
                placeholder="Должность"
                value={newEmployee.position}
                onChange={(e) => setNewEmployee({ ...newEmployee, position: e.target.value })}
              />
              <select
                className="input-field"
                value={newEmployee.role}
                onChange={(e) => setNewEmployee({ ...newEmployee, role: e.target.value as UserRole })}
              >
                <option value="Officer">Сотрудник комиссии</option>
                <option value="Admin">Администратор</option>
              </select>
            </div>
            <button type="submit" className="btn-primary">
              <Plus className="h-4 w-4" /> Добавить сотрудника
            </button>
          </form>

          <div className="card overflow-x-auto p-6">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Пользователь</th>
                  <th className="py-2 pr-3">Email</th>
                  <th className="py-2 pr-3">Роль</th>
                  <th className="py-2 pr-3">Заявлений</th>
                  <th className="py-2 pr-3">Статус</th>
                  <th className="py-2 text-right">Действие</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {users.map((u) => (
                  <tr key={u.id}>
                    <td className="py-2.5 pr-3 font-medium text-slate-900">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span>{u.fullName}</span>
                        {u.isStudent && (
                          <span className="rounded-full bg-indigo-50 px-2 py-0.5 text-[10px] font-medium text-indigo-700">
                            Студент
                          </span>
                        )}
                      </div>
                      {u.position && <div className="text-[11px] text-slate-500">{u.position}</div>}
                    </td>
                    <td className="py-2.5 pr-3 text-slate-600">{u.email}</td>
                    <td className="py-2.5 pr-3">{ROLE_LABELS[u.role]}</td>
                    <td className="py-2.5 pr-3">{u.applicationsCount}</td>
                    <td className="py-2.5 pr-3">
                      <span
                        className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${
                          u.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-red-50 text-red-700'
                        }`}
                      >
                        {u.isActive ? 'Активен' : 'Заблокирован'}
                      </span>
                    </td>
                    <td className="py-2.5 text-right">
                      <div className="flex flex-wrap justify-end gap-1.5">
                        {u.role !== 'Admin' && (
                          <button
                            type="button"
                            onClick={() => void handleMakeAdmin(u)}
                            className="inline-flex items-center gap-1 rounded-lg border border-blue-200 bg-blue-50 px-2.5 py-1 text-xs font-medium text-blue-700 hover:bg-blue-100"
                          >
                            <ShieldCheck className="h-3.5 w-3.5" /> Сделать админом
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() => void handleToggleUserActive(u)}
                          className="btn-secondary py-1 text-xs"
                        >
                          {u.isActive ? 'Отключить' : 'Включить'}
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'tokens' && (
        <div className="space-y-6">
          <div className="card space-y-3 p-6">
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div>
                <h2 className="text-base font-semibold text-slate-900">Неистекающий мастер-токен (.env / ApiAuth:MasterToken)</h2>
                <p className="text-xs text-slate-500">
                  Никогда не истекает. Передавайте в заголовке <code>Authorization: Bearer &lt;token&gt;</code> или <code>X-Api-Key: &lt;token&gt;</code> (права Admin).
                </p>
              </div>
              {masterTokenInfo?.isConfigured && masterTokenInfo.masterToken ? (
                <button
                  type="button"
                  onClick={() => void handleCopyText(masterTokenInfo.masterToken!, 'Мастер-токен API')}
                  className="btn-primary text-xs"
                >
                  <Copy className="h-3.5 w-3.5" /> Копировать мастер-токен
                </button>
              ) : (
                <span className="rounded bg-amber-50 px-2.5 py-1 text-xs text-amber-700">
                  Не задан в ApiAuth:MasterToken
                </span>
              )}
            </div>
            {masterTokenInfo?.isConfigured && masterTokenInfo.masterToken && (
              <div className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 font-mono text-xs text-slate-800">
                {masterTokenInfo.masterToken}
              </div>
            )}
          </div>

          <form onSubmit={handleIssueApiToken} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Выпустить неистекающий API-токен (БД)</h2>
            <p className="text-xs text-slate-500">
              Постоянный токен для подключения внешних систем и Swagger UI. Не истекает по времени и действует до явного отзыва.
            </p>
            <div className="flex flex-wrap items-end gap-3">
              <div className="w-64">
                <label className="label-text">Название интеграции</label>
                <input
                  required
                  className="input-field"
                  value={newApiToken.name}
                  onChange={(e) => setNewApiToken({ ...newApiToken, name: e.target.value })}
                  placeholder="Внешнее API / Скрипт"
                />
              </div>
              <div className="w-56">
                <label className="label-text">Роль токена</label>
                <select
                  className="input-field"
                  value={newApiToken.role}
                  onChange={(e) => setNewApiToken({ ...newApiToken, role: e.target.value as UserRole })}
                >
                  <option value="Admin">Администратор (Admin)</option>
                  <option value="Officer">Сотрудник комиссии (Officer)</option>
                  <option value="Applicant">Абитуриент (Applicant)</option>
                </select>
              </div>
              <button type="submit" className="btn-primary">
                <KeyRound className="h-4 w-4" /> Выпустить бессрочный токен
              </button>
            </div>
          </form>

          <div className="card overflow-x-auto p-6">
            <h3 className="mb-3 text-sm font-semibold text-slate-900">Выпущенные неистекающие API-токены</h3>
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Название</th>
                  <th className="py-2 pr-3">Токен</th>
                  <th className="py-2 pr-3">Роль</th>
                  <th className="py-2 pr-3">Статус</th>
                  <th className="py-2 pr-3">Последнее использование</th>
                  <th className="py-2 text-right">Действия</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {apiTokens.map((at) => (
                  <tr key={at.id}>
                    <td className="py-2.5 pr-3 font-medium text-slate-900">{at.name}</td>
                    <td className="py-2.5 pr-3 font-mono font-semibold text-blue-700">{at.token}</td>
                    <td className="py-2.5 pr-3">{ROLE_LABELS[at.role]}</td>
                    <td className="py-2.5 pr-3">
                      {at.isRevoked ? (
                        <span className="rounded-full bg-red-50 px-2 py-0.5 text-[11px] text-red-700">Отозван</span>
                      ) : (
                        <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-[11px] text-emerald-700">Активен (бессрочный)</span>
                      )}
                    </td>
                    <td className="py-2.5 pr-3 text-slate-500">
                      {at.lastUsedAt ? formatDateTime(at.lastUsedAt) : 'Ещё не использовался'}
                    </td>
                    <td className="py-2.5 text-right">
                      <div className="flex justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => void handleCopyText(at.token, 'API-токен')}
                          className="btn-secondary py-1 text-[11px]"
                        >
                          <Copy className="h-3 w-3" /> Копировать
                        </button>
                        {!at.isRevoked && (
                          <button
                            type="button"
                            onClick={() => void handleRevokeApiToken(at.id)}
                            className="inline-flex items-center gap-1 rounded-lg border border-red-200 bg-red-50 px-2.5 py-1 text-[11px] font-medium text-red-700 hover:bg-red-100"
                          >
                            <Trash2 className="h-3 w-3" /> Отозвать
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {apiTokens.length === 0 && (
              <p className="py-6 text-center text-sm text-slate-500">Бессрочные API-токены ещё не выпускались.</p>
            )}
          </div>

          <div className="card flex flex-wrap items-center justify-between gap-4 p-6">
            <div>
              <h2 className="text-base font-semibold text-slate-900">Быстрый JWT-токен администратора (24 часа)</h2>
              <p className="text-xs text-slate-500">
                Для авторизации в Swagger UI и внешних сервисах (или используйте <code>POST /api/auth/admin-token</code> / <code>POST /api/auth/token</code> без 2FA).
              </p>
            </div>
            <button
              type="button"
              onClick={() => void handleCopyText(getStoredToken() ?? '', 'JWT-токен (24 часа)')}
              className="btn-secondary text-xs"
            >
              <Copy className="h-3.5 w-3.5" /> Скопировать текущий 24ч JWT
            </button>
          </div>

          <form onSubmit={handleIssueRoleToken} className="card space-y-4 p-6">
            <h2 className="text-base font-semibold text-slate-900">Выпустить суточный токен назначения роли</h2>
            <p className="text-xs text-slate-500">
              Действует 24 часа. При активации этого токена (в шапке сайта «Токен роли» или через <code>POST /api/auth/apply-role-token</code>) пользователю присваивается выбранная роль в БД.
            </p>
            <div className="flex flex-wrap items-end gap-3">
              <div className="w-64">
                <label className="label-text">Роль при использовании токена</label>
                <select
                  className="input-field"
                  value={newTokenRole}
                  onChange={(e) => setNewTokenRole(e.target.value as UserRole)}
                >
                  <option value="Officer">Сотрудник приёмной комиссии (Officer)</option>
                  <option value="Admin">Администратор (Admin)</option>
                  <option value="Applicant">Абитуриент (Applicant)</option>
                </select>
              </div>
              <button type="submit" className="btn-primary">
                <KeyRound className="h-4 w-4" /> Выпустить токен на 24 часа
              </button>
            </div>
          </form>

          <div className="card overflow-x-auto p-6">
            <h3 className="mb-3 text-sm font-semibold text-slate-900">Выпущенные токены ролей</h3>
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-slate-200 text-slate-500">
                  <th className="py-2 pr-3">Токен</th>
                  <th className="py-2 pr-3">Роль</th>
                  <th className="py-2 pr-3">Истекает</th>
                  <th className="py-2 pr-3">Статус</th>
                  <th className="py-2 text-right">Копировать</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {roleTokens.map((rt) => (
                  <tr key={rt.id}>
                    <td className="py-2.5 pr-3 font-mono font-semibold text-blue-700">{rt.token}</td>
                    <td className="py-2.5 pr-3">{ROLE_LABELS[rt.targetRole]}</td>
                    <td className="py-2.5 pr-3 text-slate-500">{formatDateTime(rt.expiresAt)}</td>
                    <td className="py-2.5 pr-3">
                      {rt.isUsed ? (
                        <span className="text-emerald-700">Активирован ({rt.usedByEmail})</span>
                      ) : (
                        <span className="text-sky-700">Ожидает использования</span>
                      )}
                    </td>
                    <td className="py-2.5 text-right">
                      <button
                        type="button"
                        onClick={() => void handleCopyText(rt.token, 'Токен роли')}
                        className="btn-secondary py-1 text-[11px]"
                      >
                        <Copy className="h-3 w-3" /> Копировать
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {roleTokens.length === 0 && (
              <p className="py-6 text-center text-sm text-slate-500">Токены ещё не выпускались.</p>
            )}
          </div>
        </div>
      )}

      {tab === 'settings' && settings && (
        <form onSubmit={handleSaveSettings} className="card max-w-2xl space-y-4 p-6">
          <h2 className="text-base font-semibold text-slate-900">Системные настройки приёмной кампании</h2>
          <div>
            <label className="label-text">Название приёмной кампании</label>
            <input
              required
              className="input-field"
              value={settings.campaignName}
              onChange={(e) => setSettings({ ...settings, campaignName: e.target.value })}
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-text">Макс. заявлений на 1 абитуриента</label>
              <input
                type="number"
                min={1}
                max={50}
                className="input-field"
                value={settings.maxApplicationsPerApplicant}
                onChange={(e) =>
                  setSettings({ ...settings, maxApplicationsPerApplicant: Number(e.target.value) })
                }
              />
            </div>
            <div>
              <label className="label-text">Дата завершения приёма документов</label>
              <input
                type="date"
                className="input-field"
                value={settings.receptionDeadline || ''}
                onChange={(e) =>
                  setSettings({ ...settings, receptionDeadline: e.target.value || null })
                }
              />
            </div>
          </div>
          <label className="flex items-center gap-2 text-xs text-slate-700">
            <input
              type="checkbox"
              checked={settings.isAdmissionOpen}
              onChange={(e) => setSettings({ ...settings, isAdmissionOpen: e.target.checked })}
            />
            Приём заявлений открыт
          </label>
          <label className="flex items-center gap-2 text-xs text-slate-700">
            <input
              type="checkbox"
              checked={settings.requireOcrConfirmationBeforeSubmit}
              onChange={(e) =>
                setSettings({ ...settings, requireOcrConfirmationBeforeSubmit: e.target.checked })
              }
            />
            Требовать подтверждения результатов OCR перед отправкой заявления
          </label>
          <button type="submit" className="btn-primary">
            Сохранить настройки
          </button>
        </form>
      )}
    </div>
  );
}
