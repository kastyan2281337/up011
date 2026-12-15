# Полная документация информационной системы «Электронная приёмная абитуриентов» (СПО РФ)

## 1. Назначение системы
Информационная система **«Электронная приёмная абитуриентов»** предназначена для автоматизации приёмной кампании в образовательных организациях среднего профессионального образования (колледжах и техникумах РФ):
- регистрация абитуриентов (с подтверждением email через 6-значный 2FA-код при регистрации) и ведение персональной анкеты;
- выбор образовательных организаций, специальностей СПО (3НФ), форм и основ обучения (бюджет / платное), расстановка приоритетов и отметка об оригинале аттестата;
- загрузка документов (`PDF`, `PNG`, `JPG`, `JPEG`) и автоматическое распознавание полей (Tesseract OCR, RapidOCR/EasyOCR, PdfTextExtractor, опционально OpenAI / LM Studio Vision API) с обязательной ручной проверкой абитуриентом;
- рассмотрение заявлений и документов сотрудником приёмной комиссии, расчёт конкурсного рейтинга СПО и зачисление в учебные группы (`IsStudent = true`);
- подача и согласование заявок на место в общежитии (`DormitoryRequests`, флаг `Applicants.LivesInDormitory`), интеграционные эндпоинты для внешней системы общежития и учётной базы студентов;
- упрощённое администрирование, 1-клик назначение прав администратора, суточные токены ролей (`24 ч`) и бессрочные API-токены (`Authorization: Bearer` / `X-Api-Key`).

---

## 2. Архитектура решения и структура каталогов

Система построена по принципам Clean Architecture с разделением ответственности:

```text
up01/
├── Admissions.Domain/                 # Доменные сущности (Users, Applicants, Groups, ApiTokens, RoleTokens, DormitoryRequests...) и перечисления
├── Admissions.Application/            # DTO (Swagger DataAnnotations), интерфейсы, ApiErrorResponse, PagedResult, DomainMappers
├── Admissions.Infrastructure/         # EF Core 8 + Pomelo MySQL, 3НФ-конфигурации, миграции, DbSeeder, PBKDF2, JWT, SMTP 2FA, OCR/AI
├── Admissions.Api/                    # ASP.NET Core 8 Web API, 13 контроллеров, SmartAuth (JWT + ApiToken), Swagger UI, раздача wwwroot
│   ├── Controllers/                   # Auth, Users, Students, Dormitory, Applicants, Organizations, Subjects, Groups, Programs, Applications, Documents, Ocr, Admin
│   ├── Security/                      # ApiTokenAuthenticationHandler (Bearer / X-Api-Key)
│   ├── Middleware/                    # ExceptionHandlingMiddleware (единый ApiErrorResponse)
│   ├── Swagger/                       # StandardErrorResponsesOperationFilter (400/401/403/404/409/500)
│   └── wwwroot/                       # Собранный React-фронтенд для запуска из одного проекта в Visual Studio
├── Admissions.Tests/                  # Модульные и интеграционные тесты (MSTest + MySQL)
├── admissions-client/                 # Frontend: React 18 + TypeScript + Vite + Tailwind CSS + Lucide Icons
└── docs/                              # Документация проекта, API и задачи Taiga
```

### Поток взаимодействия (клиент–сервер)

```mermaid
flowchart LR
    UI["React SPA (admissions-client)"] -->|"REST API + Bearer JWT"| API["ASP.NET Core 8 Web API"]
    Ext["Внешние сервисы / Swagger"] -->|"Bearer / X-Api-Key (бессрочный токен)"| API
    API -->|"SmartAuth (JwtBearer / ApiToken)"| Ctrl["Контроллеры"]
    Ctrl -->|"EF Core 8 + Pomelo"| DB[("MySQL 8.0 (admissions_db)")]
    Ctrl -->|"Файлы"| FS["wwwroot / uploads"]
    Ctrl -->|"Распознавание"| OCR["Tesseract / RapidOCR / PdfTextExtractor / LM Studio"]
```

---

## 3. Роли пользователей и матрица возможностей

| Роль | Основные возможности в системе |
|---|---|
| **Абитуриент (`Applicant`)** | Регистрация с 2FA-кодом на email, вход без повторного 2FA, заполнение анкеты (СНИЛС, паспорт, база 9/11 кл., средний балл), подача заявлений с приоритетами, загрузка и OCR-распознавание документов, подтверждение распознанных данных, просмотр конкурсного рейтинга, подача заявки на общежитие (`/applicant/dormitory`). |
| **Сотрудник приёмной комиссии (`Officer`)** | Поиск, фильтрация и сортировка заявлений, проверка/отклонение документов и OCR, перевод статусов (`Submitted` → `Accepted` / `Rejected` / `Enrolled`), зачисление в учебную группу (`IsStudent = true`), рассмотрение заявок на общежитие и управление флагом `LivesInDormitory`, доступ к `/api/students/*` и `/api/users`. |
| **Администратор (`Admin`)** | Сводная статистика кампании, управление организациями, специальностями (`Subjects`), учебными группами (`Groups`), программами (`Programs`), управление пользователями и сотрудниками, назначение прав администратора в **1 клик** («Сделать админом»), выпуск/отзыв **бессрочных API-токенов**, просмотр мастер-токена из `.env`, выпуск **суточных токенов ролей (`24 ч`)**, системные настройки. |

> **Важно:** AI/OCR-модуль **не принимает** автоматических решений о зачислении — окончательную проверку документов, смену статуса заявления и одобрение общежития выполняет сотрудник или администратор.

---

## 4. Бизнес-процесс приёма, зачисления и общежития

```mermaid
flowchart TD
    R["1. Регистрация (email + пароль)"] --> V["2. Подтверждение email 6-значным 2FA-кодом"]
    V --> L["3. Вход в систему (без повторного 2FA, JWT на 24 ч)"]
    L --> P["4. Заполнение анкеты и загрузка паспорта/аттестата"]
    P --> O["5. OCR-распознавание и ручная проверка полей абитуриентом"]
    O --> S["6. Подача заявления на программу СПО и (при необходимости) заявки в общежитие"]
    S --> C["7. Проверка заявления сотрудником комиссии (Принято / На исправление / Отказ)"]
    C --> E["8. Зачисление в группу (Enrolled → IsStudent = true)"]
    E --> D["9. Одобрение общежития (LivesInDormitory = true для студента)"]
```

---

## 5. База данных (MySQL 8.0, 3НФ)

Схема приведена к 3-й нормальной форме и управляется миграциями EF Core (`InitialCreate`, `AddDormitoryAndRoleTokens`, `AddApiTokens`):

- `Users` — учётные записи (`Id`, `Email`, `PasswordHash` PBKDF2, `Role`, `IsActive`, `EmailConfirmed`, `CreatedAt`).
- `TwoFactorCodes` — одноразовые 6-значные коды подтверждения email при регистрации.
- `RoleTokens` — суточные (`24 ч`) токены назначения ролей (`RT-...`).
- `ApiTokens` — **неистекающие API-токены** (`API-...`) с поддержкой отзыва (`IsRevoked`) и отметкой `LastUsedAt`.
- `Applicants` — профили абитуриентов и студентов (`LastName`, `FirstName`, `MiddleName`, `BirthDate`, `Gender`, `Phone`, `Address`, `IsStudent`, `LivesInDormitory`).
- `ApplicantDocumentsData` — вынесенная `1:1` таблица реквизитов документов и базы образования (`Snils`, `PassportSeriesNumber`, `PassportIssuedBy`, `PassportIssueDate`, `StudyBaseId`, `PreviousSchoolName`, `CertificateNumber`, `CertificateIssueDate`, `AverageCertificateScore`).
- `DormitoryRequests` — заявки на заселение в общежитие (`ApplicantId`, `PreferredRoomType`, `HasBenefit`, `Comment`, `Status`, `ReviewedByUserId`, `ReviewComment`).
- `Employees` — профили сотрудников комиссии и администраторов.
- `EducationalOrganizations`, `Subjects`, `Groups`, `EducationLevels`, `StudyBases`, `EducationForms`, `EducationBases`, `Programs` — справочники и программы СПО в 3НФ.
- `Applications`, `ApplicationEnrollments`, `Documents`, `RecognizedData`, `ApplicationHistory`, `SystemSettings` — заявления, зачисления в группы, загруженные файлы, результаты OCR, аудит смен статусов и настройки кампании.

---

## 6. Механизмы авторизации и токены

### 6.1. Обычный вход и 2FA при регистрации
- **Регистрация** (`POST /api/auth/register`): создаёт пользователя с `EmailConfirmed = false` и отправляет 6-значный код (по SMTP при `Smtp__Enabled=true` или через `DevCodeHint` / консоль сервера). После ввода кода (`POST /api/auth/verify-2fa`) выдаётся JWT-токен сроком на **24 часа** (`Jwt:ExpirationMinutes = 1440`).
- **Вход** (`POST /api/auth/login`, `POST /api/auth/token`, `POST /api/auth/admin-token`): код с почты **не запрашивается** — при верном пароле сразу возвращается 24-часовой JWT.

### 6.2. Неистекающий токен для API-подключения
Система поддерживает два равноправных способа бессрочной авторизации через схему `SmartAuth`:
1. **Мастер-токен из конфигурации** (`ApiAuth:MasterToken` в `appsettings.json` / `.env`, значение по умолчанию для локальной разработки: `adm-master-api-token-2026`). Авторизует запрос с правами `Admin` без обращения за новым JWT.
2. **Постоянные API-токены из БД** (`ApiTokens`, формат `API-...`): выпускаются администратором во вкладке **«Токены и API»** или запросом `POST /api/auth/api-tokens`, действуют бессрочно и могут быть отозваны в любой момент (`DELETE /api/auth/api-tokens/{id}`).

Передавать неистекающий токен можно любым из двух заголовков:
- `Authorization: Bearer <token>` (работает также напрямую в окне **Authorize → Bearer** в Swagger UI);
- `X-Api-Key: <token>` (работает в **Authorize → ApiKey** в Swagger UI).

### 6.3. Упрощённая выдача прав администратора и суточные токены ролей
- Во вкладке **«Пользователи»** админ-панели для любого пользователя без роли `Admin` доступна кнопка **«Сделать админом»** (`POST /api/admin/users/{id}/make-admin`).
- Для временного делегирования роли администратор может выпустить суточный токен (`POST /api/auth/admin/role-tokens`), а пользователь — активировать его через модальное окно **«Токен роли»** в шапке сайта (`POST /api/auth/apply-role-token`).

---

## 7. OCR и локальный / внешний ИИ

- **Цифровые PDF**: обрабатываются встроенным `PdfTextExtractor` без внешних зависимостей.
- **Изображения (`PNG`, `JPG`, `JPEG`)**: распознаются через **Tesseract OCR** (`rus+eng`), а также поддерживается Python-пайплайн (`ocr_runner.py` на базе RapidOCR / EasyOCR с хранением моделей на диске `D:`).
- **Структурирование**: `RussianDocumentFieldExtractor` выделяет ФИО, дату рождения, серию и номер паспорта, СНИЛС, номер и оценки аттестата с вычислением среднего балла.
- **OpenAI / LM Studio**: подключаются опционально через конфигурацию (`OpenAI__Enabled=true`) и используются только при явном согласии пользователя (`allowExternalAiConsent: true`). См. также [LM_STUDIO_OCR_GUIDE.md](../LM_STUDIO_OCR_GUIDE.md).

---

## 8. Запуск и тестирование

1. Запустите **Open Server Panel** с включённым модулем **MySQL** (`127.0.0.1:3306`, `root`, без пароля).
2. Откройте **`Admissions.sln`** в **Visual Studio 2022** и нажмите **`F5`** (запускаемый проект — `Admissions.Api`).
3. Веб-интерфейс откроется на `http://localhost:5080/`, интерактивный **Swagger UI** — на `http://localhost:5080/swagger`.
4. Запуск всех автотестов:
   ```powershell
   dotnet test Admissions.sln -c Release
   ```
5. Подробная спецификация всех эндпоинтов и кодов ошибок: [API_DOCUMENTATION.md](API_DOCUMENTATION.md).
