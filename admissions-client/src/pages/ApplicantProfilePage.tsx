import React, { useEffect, useState } from 'react';
import { Lock, Save } from 'lucide-react';
import { apiClient } from '../lib/apiClient';
import { ApplicantProfile, EducationBase, Gender } from '../types/api';

export function ApplicantProfilePage() {
  const [profile, setProfile] = useState<ApplicantProfile | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const [form, setForm] = useState({
    lastName: '',
    firstName: '',
    middleName: '',
    birthDate: '',
    gender: '' as '' | Gender,
    phone: '',
    address: '',
    snils: '',
    passportSeriesNumber: '',
    passportIssuedBy: '',
    passportIssueDate: '',
    educationBase: '' as '' | EducationBase,
    previousSchoolName: '',
    certificateNumber: '',
    certificateIssueDate: '',
    averageCertificateScore: '',
  });

  useEffect(() => {
    apiClient
      .get<ApplicantProfile>('/applicants/profile')
      .then((p) => {
        setProfile(p);
        setForm({
          lastName: p.lastName || '',
          firstName: p.firstName || '',
          middleName: p.middleName || '',
          birthDate: p.birthDate || '',
          gender: p.gender || '',
          phone: p.phone || '',
          address: p.address || '',
          snils: p.snils || '',
          passportSeriesNumber: p.passportSeriesNumber || '',
          passportIssuedBy: p.passportIssuedBy || '',
          passportIssueDate: p.passportIssueDate || '',
          educationBase: p.educationBase || '',
          previousSchoolName: p.previousSchoolName || '',
          certificateNumber: p.certificateNumber || '',
          certificateIssueDate: p.certificateIssueDate || '',
          averageCertificateScore: p.averageCertificateScore != null ? String(p.averageCertificateScore) : '',
        });
      })
      .catch((err: Error) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    setSaving(true);

    try {
      const updated = await apiClient.put<ApplicantProfile>('/applicants/profile', {
        lastName: form.lastName.trim(),
        firstName: form.firstName.trim(),
        middleName: form.middleName.trim() || null,
        birthDate: form.birthDate || null,
        gender: form.gender || null,
        phone: form.phone.trim() || null,
        address: form.address.trim() || null,
        snils: form.snils.trim() || null,
        passportSeriesNumber: form.passportSeriesNumber.trim() || null,
        passportIssuedBy: form.passportIssuedBy.trim() || null,
        passportIssueDate: form.passportIssueDate || null,
        educationBase: form.educationBase || null,
        previousSchoolName: form.previousSchoolName.trim() || null,
        certificateNumber: form.certificateNumber.trim() || null,
        certificateIssueDate: form.certificateIssueDate || null,
        averageCertificateScore: form.averageCertificateScore ? Number(form.averageCertificateScore) : null,
      });
      setProfile(updated);
      setSuccess('Анкета успешно сохранена в базе данных.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось сохранить анкету.');
    } finally {
      setSaving(false);
    }
  };

  if (loading) return <div className="py-12 text-center text-sm text-slate-500">Загрузка анкеты...</div>;
  if (!profile) return <div className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</div>;

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Личный профиль и анкета абитуриента</h1>
          <p className="text-sm text-slate-500">
            Данные паспорта и аттестата можно заполнить вручную или подставить автоматически после OCR-проверки.
          </p>
        </div>
        <div className="rounded-lg border border-blue-200 bg-blue-50 px-3 py-1.5 text-xs font-semibold text-blue-700">
          Заполнено: {profile.completenessPercent}%
        </div>
      </div>

      {!profile.isEditable && (
        <div className="flex items-center gap-2.5 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          <Lock className="h-4 w-4 shrink-0 text-amber-600" />
          Редактирование заблокировано, так как все ваши заявления отправлены в комиссию или уже проверены. Для внесения правок сотрудник может перевести заявление в статус «Требуются исправления».
        </div>
      )}

      {error && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">{error}</div>
      )}
      {success && (
        <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">{success}</div>
      )}

      <form onSubmit={handleSubmit} className="space-y-6">
        <div className="card p-6">
          <h2 className="mb-4 text-base font-semibold text-slate-900">Персональные данные</h2>
          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-text">Фамилия *</label>
              <input
                type="text"
                required
                disabled={!profile.isEditable}
                className="input-field"
                value={form.lastName}
                onChange={(e) => setForm({ ...form, lastName: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Имя *</label>
              <input
                type="text"
                required
                disabled={!profile.isEditable}
                className="input-field"
                value={form.firstName}
                onChange={(e) => setForm({ ...form, firstName: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Отчество</label>
              <input
                type="text"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.middleName}
                onChange={(e) => setForm({ ...form, middleName: e.target.value })}
              />
            </div>
          </div>

          <div className="mt-4 grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-text">Дата рождения *</label>
              <input
                type="date"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.birthDate}
                onChange={(e) => setForm({ ...form, birthDate: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Пол</label>
              <select
                disabled={!profile.isEditable}
                className="input-field"
                value={form.gender}
                onChange={(e) => setForm({ ...form, gender: e.target.value as '' | Gender })}
              >
                <option value="">Не указан</option>
                <option value="Male">Мужской</option>
                <option value="Female">Женский</option>
              </select>
            </div>
            <div>
              <label className="label-text">СНИЛС (для конкурса СПО) *</label>
              <input
                type="text"
                disabled={!profile.isEditable}
                className="input-field"
                placeholder="123-456-789 00"
                value={form.snils}
                onChange={(e) => setForm({ ...form, snils: e.target.value })}
              />
            </div>
          </div>

          <div className="mt-4 grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-text">Номер телефона *</label>
              <input
                type="tel"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.phone}
                onChange={(e) => setForm({ ...form, phone: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Электронная почта</label>
              <input type="email" disabled className="input-field" value={profile.email} />
            </div>
          </div>

          <div className="mt-4">
            <label className="label-text">Адрес проживания</label>
            <input
              type="text"
              disabled={!profile.isEditable}
              className="input-field"
              value={form.address}
              onChange={(e) => setForm({ ...form, address: e.target.value })}
              placeholder="г. Екатеринбург, ул. ..."
            />
          </div>
        </div>

        <div className="card p-6">
          <h2 className="mb-4 text-base font-semibold text-slate-900">Паспортные данные (РФ)</h2>
          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-text">Серия и номер</label>
              <input
                type="text"
                disabled={!profile.isEditable}
                className="input-field"
                placeholder="6524 123456"
                value={form.passportSeriesNumber}
                onChange={(e) => setForm({ ...form, passportSeriesNumber: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Дата выдачи</label>
              <input
                type="date"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.passportIssueDate}
                onChange={(e) => setForm({ ...form, passportIssueDate: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Кем выдан</label>
              <input
                type="text"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.passportIssuedBy}
                onChange={(e) => setForm({ ...form, passportIssuedBy: e.target.value })}
              />
            </div>
          </div>
        </div>

        <div className="card p-6">
          <h2 className="mb-4 text-base font-semibold text-slate-900">Документ об образовании (СПО)</h2>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div>
              <label className="label-text">База поступления *</label>
              <select
                disabled={!profile.isEditable}
                className="input-field"
                value={form.educationBase}
                onChange={(e) => setForm({ ...form, educationBase: e.target.value as '' | EducationBase })}
              >
                <option value="">Выберите...</option>
                <option value="Grade9">На базе 9 классов</option>
                <option value="Grade11">На базе 11 классов</option>
              </select>
            </div>
            <div>
              <label className="label-text">Номер аттестата / диплома</label>
              <input
                type="text"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.certificateNumber}
                onChange={(e) => setForm({ ...form, certificateNumber: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Дата выдачи аттестата</label>
              <input
                type="date"
                disabled={!profile.isEditable}
                className="input-field"
                value={form.certificateIssueDate}
                onChange={(e) => setForm({ ...form, certificateIssueDate: e.target.value })}
              />
            </div>
            <div>
              <label className="label-text">Средний балл аттестата *</label>
              <input
                type="number"
                step="0.01"
                min="2.00"
                max="5.00"
                disabled={!profile.isEditable}
                className="input-field"
                placeholder="4.75"
                value={form.averageCertificateScore}
                onChange={(e) => setForm({ ...form, averageCertificateScore: e.target.value })}
              />
            </div>
          </div>
          <div className="mt-4">
            <label className="label-text">Наименование предыдущей образовательной организации</label>
            <input
              type="text"
              disabled={!profile.isEditable}
              className="input-field"
              placeholder="МАОУ СОШ № ..."
              value={form.previousSchoolName}
              onChange={(e) => setForm({ ...form, previousSchoolName: e.target.value })}
            />
          </div>
        </div>

        {profile.isEditable && (
          <div className="flex justify-end">
            <button type="submit" disabled={saving} className="btn-primary px-6 py-2.5">
              <Save className="h-4 w-4" />
              {saving ? 'Сохранение...' : 'Сохранить анкету'}
            </button>
          </div>
        )}
      </form>
    </div>
  );
}
