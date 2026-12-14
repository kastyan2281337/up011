import { useEffect, useState } from 'react';
import {
  AlertCircle,
  BookOpen,
  ClipboardList,
  FileCheck2,
  FileScan,
  Upload,
  UserCheck,
} from 'lucide-react';
import { StatusBadge } from '../components/StatusBadge';
import { apiClient } from '../lib/apiClient';
import { EDU_BASIS_LABELS, formatDate } from '../lib/formatters';
import { Link } from '../lib/router';
import { ApplicantDashboard, ApplicationListItem } from '../types/api';

export function ApplicantDashboardPage() {
  const [dashboard, setDashboard] = useState<ApplicantDashboard | null>(null);
  const [applications, setApplications] = useState<ApplicationListItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([
      apiClient.get<ApplicantDashboard>('/applicants/dashboard'),
      apiClient.get<ApplicationListItem[]>('/applications/my'),
    ])
      .then(([dash, apps]) => {
        setDashboard(dash);
        setApplications(apps);
      })
      .catch((err: Error) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка личного кабинета...</div>;
  if (error) return <div className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</div>;
  if (!dashboard) return null;

  return (
    <div className="space-y-6">
      <div className="card flex flex-col justify-between gap-4 p-6 sm:flex-row sm:items-center">
        <div>
          <p className="text-xs font-medium text-blue-600">
            {dashboard.campaignName} • {dashboard.isAdmissionOpen ? 'Приём открыт' : 'Приём закрыт'}
            {dashboard.receptionDeadline ? ` до ${formatDate(dashboard.receptionDeadline)}` : ''}
          </p>
          <h1 className="mt-1 text-2xl font-bold text-slate-900">
            Добро пожаловать, {dashboard.greetingName}!
          </h1>
          <div className="mt-1.5 flex flex-wrap items-center gap-2 text-sm text-slate-500">
            <span>Управляйте анкетой, документами, результатами OCR и приоритетами специальностей СПО.</span>
            {dashboard.isStudent && (
              <span className="inline-flex items-center rounded-full border border-indigo-200 bg-indigo-50 px-2.5 py-0.5 text-xs font-semibold text-indigo-700">
                Статус: Студент {dashboard.enrolledGroupName ? `• Группа ${dashboard.enrolledGroupName}` : ''}
              </span>
            )}
            {dashboard.livesInDormitory && (
              <span className="inline-flex items-center rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-xs font-semibold text-emerald-700">
                Проживает в общежитии
              </span>
            )}
          </div>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link to="/applicant/profile" className="btn-secondary">
            Заполнить анкету
          </Link>
          <Link to="/applicant/dormitory" className="btn-secondary">
            Общежитие
          </Link>
          <Link to="/programs" className="btn-primary">
            Выбрать специальность
          </Link>
        </div>
      </div>

      {dashboard.pendingOcrConfirmations > 0 && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-200 bg-amber-50 px-5 py-3.5 text-sm text-amber-900">
          <div className="flex items-center gap-2.5">
            <AlertCircle className="h-5 w-5 shrink-0 text-amber-600" />
            <span>
              У вас есть документы с неподтверждёнными результатами OCR ({dashboard.pendingOcrConfirmations} шт.). Проверьте и подтвердите поля перед отправкой.
            </span>
          </div>
          <Link to="/applicant/ocr" className="font-medium text-amber-900 underline">
            Проверить OCR →
          </Link>
        </div>
      )}

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="card p-5">
          <div className="flex items-center justify-between text-xs text-slate-500">
            <span>Заполненность анкеты</span>
            <UserCheck className="h-4 w-4 text-blue-600" />
          </div>
          <div className="mt-2 text-2xl font-bold text-slate-900">{dashboard.profileCompletenessPercent}%</div>
          <div className="mt-2 h-2 w-full overflow-hidden rounded-full bg-slate-100">
            <div
              className="h-full rounded-full bg-blue-600 transition-all"
              style={{ width: `${dashboard.profileCompletenessPercent}%` }}
            />
          </div>
          <p className="mt-2 text-xs text-slate-500">
            СНИЛС: {dashboard.hasSnils ? 'указан' : 'не указан'} • Средний балл:{' '}
            {dashboard.averageCertificateScore ?? '—'}
          </p>
        </div>

        <div className="card p-5">
          <div className="flex items-center justify-between text-xs text-slate-500">
            <span>Мои заявления</span>
            <ClipboardList className="h-4 w-4 text-blue-600" />
          </div>
          <div className="mt-2 text-2xl font-bold text-slate-900">{dashboard.totalApplications}</div>
          <p className="mt-2 text-xs text-slate-500">
            Отправлено в комиссию: {dashboard.submittedApplications}
          </p>
          <Link to="/applicant/applications" className="mt-3 inline-block text-xs font-medium text-blue-600 hover:underline">
            Открыть заявления →
          </Link>
        </div>

        <div className="card p-5">
          <div className="flex items-center justify-between text-xs text-slate-500">
            <span>Документы</span>
            <FileCheck2 className="h-4 w-4 text-blue-600" />
          </div>
          <div className="mt-2 text-2xl font-bold text-slate-900">{dashboard.totalDocuments}</div>
          <p className="mt-2 text-xs text-slate-500">
            Подтверждено комиссией: {dashboard.verifiedDocuments}
          </p>
          <Link to="/applicant/documents" className="mt-3 inline-block text-xs font-medium text-blue-600 hover:underline">
            Загрузить документы →
          </Link>
        </div>

        <div className="card p-5">
          <div className="flex items-center justify-between text-xs text-slate-500">
            <span>Быстрые действия</span>
            <FileScan className="h-4 w-4 text-blue-600" />
          </div>
          <div className="mt-3 flex flex-col gap-2 text-xs">
            <Link to="/applicant/documents" className="flex items-center gap-1.5 font-medium text-slate-700 hover:text-blue-600">
              <Upload className="h-3.5 w-3.5" /> Загрузка паспорта и аттестата
            </Link>
            <Link to="/applicant/ocr" className="flex items-center gap-1.5 font-medium text-slate-700 hover:text-blue-600">
              <FileScan className="h-3.5 w-3.5" /> Распознавание и проверка OCR
            </Link>
            <Link to="/programs" className="flex items-center gap-1.5 font-medium text-slate-700 hover:text-blue-600">
              <BookOpen className="h-3.5 w-3.5" /> Каталог специальностей СПО
            </Link>
          </div>
        </div>
      </div>

      <div className="card p-6">
        <div className="mb-4 flex items-center justify-between">
          <h2 className="text-base font-semibold text-slate-900">Текущие заявления по приоритетам</h2>
          <Link to="/applicant/applications" className="text-xs font-medium text-blue-600 hover:underline">
            Управление и рейтинг →
          </Link>
        </div>
        {applications.length === 0 ? (
          <div className="rounded-lg border border-dashed border-slate-200 p-8 text-center text-sm text-slate-500">
            У вас пока нет выбранных специальностей.{' '}
            <Link to="/programs" className="font-medium text-blue-600 hover:underline">
              Выберите специальность СПО
            </Link>
            , чтобы создать черновик заявления.
          </div>
        ) : (
          <div className="divide-y divide-slate-100">
            {applications.map((app) => (
              <div key={app.id} className="flex flex-col justify-between gap-3 py-3.5 sm:flex-row sm:items-center">
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="rounded bg-blue-50 px-2 py-0.5 text-xs font-semibold text-blue-700">
                      Приоритет {app.priority}
                    </span>
                    <span className="font-mono text-xs text-slate-500">{app.programCode}</span>
                    <span className="text-sm font-semibold text-slate-900">{app.programName}</span>
                  </div>
                  <div className="mt-1 text-xs text-slate-500">
                    {app.organizationShortName} • {EDU_BASIS_LABELS[app.educationBasis]} • Документов: {app.documentsCount}
                    {app.originalSubmitted ? ' • Оригинал аттестата отмечен' : ''}
                  </div>
                  {app.comment && (
                    <div className="mt-1.5 text-xs text-slate-700">
                      <span className="font-medium">Комментарий:</span> {app.comment}
                    </div>
                  )}
                </div>
                <div className="flex items-center gap-3">
                  <StatusBadge status={app.status} />
                  <Link to="/applicant/applications" className="btn-secondary py-1 text-xs">
                    Подробнее
                  </Link>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
