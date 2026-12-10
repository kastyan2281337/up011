import { useEffect, useState } from 'react';
import {
  ArrowRight,
  Award,
  BookOpen,
  CheckCircle2,
  FileScan,
  FileText,
  ShieldCheck,
  UserPlus,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { apiClient } from '../lib/apiClient';
import { EDU_BASE_LABELS, EDU_BASIS_LABELS, EDU_FORM_LABELS, formatDate } from '../lib/formatters';
import { Link } from '../lib/router';
import { StudyProgram, SystemSettings } from '../types/api';

export function HomePage() {
  const { user } = useAuth();
  const [programs, setPrograms] = useState<StudyProgram[]>([]);
  const [settings, setSettings] = useState<SystemSettings | null>(null);

  useEffect(() => {
    apiClient.get<StudyProgram[]>('/programs').then(setPrograms).catch(() => {});
    apiClient.get<SystemSettings>('/admin/settings').then(setSettings).catch(() => {});
  }, []);

  const dashboardPath =
    user?.role === 'Admin' ? '/admin' : user?.role === 'Officer' ? '/officer' : '/applicant/dashboard';

  const steps = [
    {
      icon: UserPlus,
      title: '1. Регистрация и анкета',
      desc: 'Создайте личный кабинет, заполните контакты, СНИЛС и базовый уровень образования (9 или 11 классов).',
    },
    {
      icon: BookOpen,
      title: '2. Выбор специальностей СПО',
      desc: 'Подайте заявления на несколько направлений подготовки с расстановкой приоритетов и указанием оригинала аттестата.',
    },
    {
      icon: FileScan,
      title: '3. Загрузка и OCR-распознавание',
      desc: 'Загрузите паспорт и аттестат (PDF/PNG/JPG). Система автоматически распознает поля и средний балл для проверки.',
    },
    {
      icon: CheckCircle2,
      title: '4. Проверка и рейтинг',
      desc: 'Сотрудник приёмной комиссии проверяет документы, а вы отслеживаете статус и место в конкурсном списке СПО.',
    },
  ];

  return (
    <div className="space-y-8">
      <section className="card p-6 sm:p-10">
        <div className="max-w-3xl space-y-4">
          <div className="inline-flex items-center gap-2 rounded-full border border-blue-200 bg-blue-50 px-3 py-1 text-xs font-medium text-blue-700">
            <ShieldCheck className="h-3.5 w-3.5" />
            {settings?.campaignName || 'Приёмная кампания СПО'}
            {settings?.receptionDeadline ? ` • приём до ${formatDate(settings.receptionDeadline)}` : ''}
          </div>
          <h1 className="text-2xl font-bold tracking-tight text-slate-900 sm:text-4xl">
            Электронная приёмная абитуриентов
          </h1>
          <p className="text-base leading-relaxed text-slate-600">
            Официальный сервис подачи заявлений на программы среднего профессионального образования (колледжи и техникумы РФ).
            Автоматическое извлечение данных из паспорта и аттестата, учёт приоритетов и прозрачный конкурсный рейтинг по среднему баллу.
          </p>

          <div className="flex flex-wrap gap-3 pt-2">
            {user ? (
              <Link to={dashboardPath} className="btn-primary px-5 py-2.5">
                Перейти в личный кабинет
                <ArrowRight className="h-4 w-4" />
              </Link>
            ) : (
              <>
                <Link to="/register" className="btn-primary px-5 py-2.5">
                  Подать заявление
                  <ArrowRight className="h-4 w-4" />
                </Link>
                <Link to="/login" className="btn-secondary px-5 py-2.5">
                  Войти
                </Link>
              </>
            )}
            <Link to="/programs" className="btn-secondary px-5 py-2.5">
              Смотреть специальности ({programs.length})
            </Link>
          </div>
        </div>
      </section>

      <section className="space-y-4">
        <h2 className="text-lg font-semibold text-slate-900">Порядок поступления в СПО</h2>
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {steps.map((s) => (
            <div key={s.title} className="card p-5">
              <div className="mb-3 flex h-9 w-9 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
                <s.icon className="h-5 w-5" />
              </div>
              <h3 className="text-sm font-semibold text-slate-900">{s.title}</h3>
              <p className="mt-1.5 text-xs leading-relaxed text-slate-600">{s.desc}</p>
            </div>
          ))}
        </div>
      </section>

      <section className="card p-6">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="text-lg font-semibold text-slate-900">Необходимые документы (СПО РФ)</h2>
            <p className="text-xs text-slate-500">
              Конкурс проводится по среднему баллу аттестата. Решение о зачислении принимает приёмная комиссия.
            </p>
          </div>
        </div>
        <div className="grid gap-3 text-sm text-slate-700 sm:grid-cols-2 lg:grid-cols-4">
          <div className="flex items-start gap-2.5 rounded-lg border border-slate-100 bg-slate-50 p-3">
            <FileText className="mt-0.5 h-4 w-4 shrink-0 text-blue-600" />
            <div>
              <div className="font-medium text-slate-900">Паспорт</div>
              <div className="text-xs text-slate-500">Разворот с фото и регистрацией (PDF, PNG, JPG)</div>
            </div>
          </div>
          <div className="flex items-start gap-2.5 rounded-lg border border-slate-100 bg-slate-50 p-3">
            <Award className="mt-0.5 h-4 w-4 shrink-0 text-blue-600" />
            <div>
              <div className="font-medium text-slate-900">Аттестат (9 / 11 кл.)</div>
              <div className="text-xs text-slate-500">С приложением и оценками для расчёта среднего балла</div>
            </div>
          </div>
          <div className="flex items-start gap-2.5 rounded-lg border border-slate-100 bg-slate-50 p-3">
            <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-blue-600" />
            <div>
              <div className="font-medium text-slate-900">СНИЛС</div>
              <div className="text-xs text-slate-500">Обязателен для формирования конкурсных списков</div>
            </div>
          </div>
          <div className="flex items-start gap-2.5 rounded-lg border border-slate-100 bg-slate-50 p-3">
            <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-blue-600" />
            <div>
              <div className="font-medium text-slate-900">Справка 086/у</div>
              <div className="text-xs text-slate-500">Только для специальностей из перечня Правительства РФ</div>
            </div>
          </div>
        </div>
      </section>

      {programs.length > 0 && (
        <section className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-lg font-semibold text-slate-900">Открытые направления подготовки</h2>
            <Link to="/programs" className="text-sm font-medium text-blue-600 hover:text-blue-700">
              Все специальности →
            </Link>
          </div>
          <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
            {programs.slice(0, 6).map((p) => (
              <div key={p.id} className="card flex flex-col justify-between p-5">
                <div>
                  <div className="flex items-center justify-between gap-2 text-xs text-slate-500">
                    <span className="font-mono font-semibold text-blue-700">{p.code}</span>
                    <span>{p.organizationShortName}</span>
                  </div>
                  <h3 className="mt-1.5 text-sm font-semibold text-slate-900">{p.name}</h3>
                  <div className="mt-2 flex flex-wrap gap-1.5 text-[11px]">
                    <span className="rounded bg-slate-100 px-2 py-0.5 text-slate-700">
                      {EDU_BASE_LABELS[p.baseEducation]}
                    </span>
                    <span className="rounded bg-slate-100 px-2 py-0.5 text-slate-700">
                      {EDU_FORM_LABELS[p.educationForm]}
                    </span>
                    <span className="rounded bg-blue-50 px-2 py-0.5 text-blue-700">
                      {EDU_BASIS_LABELS[p.educationBasis]}
                    </span>
                  </div>
                </div>
                <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-3 text-xs text-slate-600">
                  <span>Мест: бюджет {p.budgetSeats} / платное {p.paidSeats}</span>
                  <Link to="/programs" className="font-medium text-blue-600 hover:underline">
                    Выбрать
                  </Link>
                </div>
              </div>
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
