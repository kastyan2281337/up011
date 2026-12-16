import { useEffect, useState } from 'react';
import { ArrowRight } from 'lucide-react';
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
    { num: '1', title: 'Регистрация', desc: 'Создайте кабинет и подтвердите email.' },
    { num: '2', title: 'Выбор специальности', desc: 'Выберите направление СПО, форму и бюджет/платное.' },
    { num: '3', title: 'Документы и OCR', desc: 'Загрузите паспорт и аттестат — данные подставятся в анкету.' },
    { num: '4', title: 'Зачисление в группу', desc: 'Отслеживайте проверку, статус и учебную группу.' },
  ];

  return (
    <div className="mx-auto max-w-5xl space-y-8">
      <section className="card border-l-4 border-l-blue-600 p-6 sm:p-8">
        <p className="text-xs font-medium text-blue-700">
          {settings?.campaignName || 'Приёмная кампания СПО'}
          {settings?.receptionDeadline ? ` • приём до ${formatDate(settings.receptionDeadline)}` : ''}
        </p>
        <h1 className="mt-2 text-2xl font-bold text-gray-900 sm:text-3xl">
          Электронная приёмная абитуриентов
        </h1>
        <p className="mt-2 max-w-2xl text-sm leading-relaxed text-gray-600">
          Подача заявлений в колледжи и техникумы, загрузка и OCR-распознавание документов, проверка приёмной комиссией и зачисление в учебные группы.
        </p>

        <div className="mt-5 flex flex-wrap gap-3">
          {user ? (
            <Link to={dashboardPath} className="btn-primary">
              Личный кабинет
              <ArrowRight className="h-4 w-4" />
            </Link>
          ) : (
            <>
              <Link to="/register" className="btn-primary">
                Подать заявление
                <ArrowRight className="h-4 w-4" />
              </Link>
              <Link to="/login" className="btn-secondary">
                Войти
              </Link>
            </>
          )}
          <Link to="/programs" className="btn-secondary">
            Специальности ({programs.length})
          </Link>
        </div>
      </section>

      <section className="card p-6">
        <h2 className="text-base font-semibold text-gray-900">Как подать документы</h2>
        <div className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {steps.map((s) => (
            <div key={s.num} className="border-t border-gray-200 pt-3">
              <span className="text-xs font-bold text-blue-600">Шаг {s.num}</span>
              <h3 className="mt-1 text-sm font-semibold text-gray-900">{s.title}</h3>
              <p className="mt-1 text-xs text-gray-600">{s.desc}</p>
            </div>
          ))}
        </div>
      </section>

      {programs.length > 0 && (
        <section className="card p-6">
          <div className="mb-4 flex items-center justify-between">
            <h2 className="text-base font-semibold text-gray-900">Доступные специальности СПО</h2>
            <Link to="/programs" className="text-xs font-medium text-blue-600 hover:underline">
              Смотреть все →
            </Link>
          </div>
          <div className="divide-y divide-gray-100">
            {programs.slice(0, 6).map((p) => (
              <div key={p.id} className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm">
                <div>
                  <span className="font-mono text-xs font-semibold text-blue-700">{p.code}</span>{' '}
                  <span className="font-medium text-gray-900">{p.name}</span>
                  <div className="mt-0.5 text-xs text-gray-500">
                    {p.organizationShortName} • {EDU_BASE_LABELS[p.baseEducation]} • {EDU_FORM_LABELS[p.educationForm]} • {EDU_BASIS_LABELS[p.educationBasis]}
                  </div>
                </div>
                <div className="text-xs text-gray-600">
                  Мест: {p.budgetSeats} бюдж. / {p.paidSeats} платн.
                </div>
              </div>
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
