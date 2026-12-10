import { useEffect, useState } from 'react';
import { BookOpen, Check, Plus, Search } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { apiClient } from '../lib/apiClient';
import { EDU_BASE_LABELS, EDU_BASIS_LABELS, EDU_FORM_LABELS } from '../lib/formatters';
import { Link, useNavigate } from '../lib/router';
import {
  ApplicationListItem,
  EducationBase,
  EducationBasis,
  EducationForm,
  Organization,
  StudyProgram,
} from '../types/api';

export function ProgramsCatalogPage() {
  const { user } = useAuth();
  const navigate = useNavigate();

  const [orgs, setOrgs] = useState<Organization[]>([]);
  const [programs, setPrograms] = useState<StudyProgram[]>([]);
  const [myApps, setMyApps] = useState<ApplicationListItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const [organizationId, setOrganizationId] = useState('');
  const [baseEducation, setBaseEducation] = useState('');
  const [educationForm, setEducationForm] = useState('');
  const [educationBasis, setEducationBasis] = useState('');
  const [search, setSearch] = useState('');

  const [originalSelected, setOriginalSelected] = useState(false);
  const [creatingProgramId, setCreatingProgramId] = useState<string | null>(null);

  const loadPrograms = async () => {
    setLoading(true);
    try {
      const list = await apiClient.get<StudyProgram[]>('/programs', {
        organizationId,
        baseEducation,
        educationForm,
        educationBasis,
        search,
      });
      setPrograms(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ошибка загрузки специальностей.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    apiClient.get<Organization[]>('/organizations').then(setOrgs).catch(() => {});
    if (user?.role === 'Applicant') {
      apiClient.get<ApplicationListItem[]>('/applications/my').then(setMyApps).catch(() => {});
    }
  }, [user?.role]);

  useEffect(() => {
    void loadPrograms();
  }, [organizationId, baseEducation, educationForm, educationBasis]);

  const handleApply = async (programId: string) => {
    if (!user) {
      navigate('/register');
      return;
    }
    setError(null);
    setMessage(null);
    setCreatingProgramId(programId);
    try {
      const created = await apiClient.post<ApplicationListItem>('/applications', {
        programId,
        originalSubmitted: originalSelected,
      });
      setMyApps((prev) => [...prev, created]);
      setMessage(
        `Черновик заявления на специальность ${created.programCode} (приоритет ${created.priority}) создан. Перейдите в «Документы» для загрузки паспорта и аттестата.`
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось создать заявление.');
    } finally {
      setCreatingProgramId(null);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Выбор специальности СПО</h1>
          <p className="text-sm text-slate-500">
            Фильтруйте направления по организации, базе образования (9 или 11 классов), форме и основе обучения.
          </p>
        </div>
        {user?.role === 'Applicant' && (
          <Link to="/applicant/applications" className="btn-secondary">
            Мои заявления ({myApps.length})
          </Link>
        )}
      </div>

      <div className="card p-5">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <div>
            <label className="label-text">Организация</label>
            <select
              className="input-field"
              value={organizationId}
              onChange={(e) => setOrganizationId(e.target.value)}
            >
              <option value="">Все организации</option>
              {orgs.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.shortName} ({o.city})
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="label-text">База образования</label>
            <select
              className="input-field"
              value={baseEducation}
              onChange={(e) => setBaseEducation(e.target.value as '' | EducationBase)}
            >
              <option value="">Любая</option>
              <option value="Grade9">9 классов</option>
              <option value="Grade11">11 классов</option>
            </select>
          </div>
          <div>
            <label className="label-text">Форма обучения</label>
            <select
              className="input-field"
              value={educationForm}
              onChange={(e) => setEducationForm(e.target.value as '' | EducationForm)}
            >
              <option value="">Любая</option>
              <option value="FullTime">Очная</option>
              <option value="PartTime">Очно-заочная</option>
              <option value="Extramural">Заочная</option>
            </select>
          </div>
          <div>
            <label className="label-text">Основа</label>
            <select
              className="input-field"
              value={educationBasis}
              onChange={(e) => setEducationBasis(e.target.value as '' | EducationBasis)}
            >
              <option value="">Любая</option>
              <option value="Budget">Бюджет</option>
              <option value="Paid">Платное</option>
            </select>
          </div>
          <div>
            <label className="label-text">Поиск по коду/названию</label>
            <div className="flex gap-1.5">
              <input
                type="text"
                className="input-field"
                placeholder="09.02.07..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') void loadPrograms();
                }}
              />
              <button type="button" onClick={() => void loadPrograms()} className="btn-secondary px-3" title="Найти">
                <Search className="h-4 w-4" />
              </button>
            </div>
          </div>
        </div>

        {user?.role === 'Applicant' && (
          <label className="mt-4 inline-flex items-center gap-2 text-xs text-slate-700">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-blue-600"
              checked={originalSelected}
              onChange={(e) => setOriginalSelected(e.target.checked)}
            />
            Отметить «Подаю оригинал аттестата» при добавлении специальности (для бюджета СПО)
          </label>
        )}
      </div>

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {message && (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-800">
          <span>{message}</span>
          <Link to="/applicant/documents" className="font-semibold underline">
            Перейти к документам →
          </Link>
        </div>
      )}

      {loading ? (
        <div className="py-12 text-center text-sm text-slate-500">Загрузка каталога специальностей...</div>
      ) : programs.length === 0 ? (
        <div className="card p-8 text-center text-sm text-slate-500">
          По заданным фильтрам специальности не найдены.
        </div>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {programs.map((p) => {
            const alreadyApplied = myApps.find((a) => a.programId === p.id);
            return (
              <div key={p.id} className="card flex flex-col justify-between p-5">
                <div>
                  <div className="flex items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-1.5 rounded bg-blue-50 px-2.5 py-0.5 font-mono text-xs font-semibold text-blue-700">
                      <BookOpen className="h-3.5 w-3.5" />
                      {p.code}
                    </span>
                    <span className="text-xs font-medium text-slate-500">{p.organizationName}</span>
                  </div>
                  <h2 className="mt-2 text-base font-semibold text-slate-900">{p.name}</h2>
                  {p.description && (
                    <p className="mt-1.5 text-xs leading-relaxed text-slate-600">{p.description}</p>
                  )}

                  <div className="mt-3 flex flex-wrap gap-1.5 text-xs">
                    <span className="rounded-md bg-slate-100 px-2 py-0.5 text-slate-700">
                      {EDU_BASE_LABELS[p.baseEducation]}
                    </span>
                    <span className="rounded-md bg-slate-100 px-2 py-0.5 text-slate-700">
                      {EDU_FORM_LABELS[p.educationForm]}
                    </span>
                    <span className="rounded-md bg-sky-50 px-2 py-0.5 text-sky-700">
                      {EDU_BASIS_LABELS[p.educationBasis]}
                    </span>
                    <span className="rounded-md bg-slate-100 px-2 py-0.5 text-slate-600">
                      Срок: {Math.floor(p.durationMonths / 12)} г. {p.durationMonths % 12} мес.
                    </span>
                    {p.requiresMedicalCertificate && (
                      <span className="rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-amber-800">
                        Требуется справка 086/у
                      </span>
                    )}
                  </div>
                </div>

                <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3">
                  <div className="text-xs text-slate-600">
                    Мест: бюджет <strong>{p.budgetSeats}</strong> • платное <strong>{p.paidSeats}</strong>
                  </div>

                  {alreadyApplied ? (
                    <span className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-1.5 text-xs font-medium text-emerald-700">
                      <Check className="h-3.5 w-3.5" />
                      Выбрано (приоритет {alreadyApplied.priority})
                    </span>
                  ) : user?.role === 'Officer' || user?.role === 'Admin' ? (
                    <span className="text-xs text-slate-400">Только для абитуриентов</span>
                  ) : (
                    <button
                      type="button"
                      disabled={creatingProgramId === p.id}
                      onClick={() => void handleApply(p.id)}
                      className="btn-primary py-1.5 text-xs"
                    >
                      <Plus className="h-3.5 w-3.5" />
                      {creatingProgramId === p.id ? 'Добавление...' : 'Подать заявление'}
                    </button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
