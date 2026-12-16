# Полная документация информационной системы «Электронная приёмная абитуриентов» (СПО РФ)

## 1. Назначение и состав системы
Информационная система **«Электронная приёмная абитуриентов»** автоматизирует приём абитуриентов в колледжи и техникумы:
- регистрация с подтверждением email через 6-значный код (2FA только при регистрации) и прямой вход без повторного кода;
- ведение анкеты (ФИО, контакты, СНИЛС, паспорт, база 9/11 классов, средний балл аттестата);
- подача заявлений на специальности СПО (3НФ) с приоритетами и отметкой об оригинале аттестата;
- загрузка документов (`PDF`, `PNG`, `JPG`, `JPEG`) и OCR-распознавание (`Tesseract OCR`, `RapidOCR/EasyOCR`, `PdfTextExtractor`, опциональный `OpenAI / LM Studio`) с ручным подтверждением;
- проверка заявлений приёмной комиссией, **прямое зачисление и перевод студентов в учебные группы** (`IsStudent = true`), конкурсный рейтинг;
- подача и рассмотрение заявок на общежитие (`LivesInDormitory`), интеграционные эндпоинты для внешней базы студентов/общежития;
- выдача суточных (`24 ч`) и **неистекающих API-токенов** (`Bearer` / `X-Api-Key`), назначение прав администратора в 1 клик, эндпоинт `GET /api/users` с `passwordHash`.

---

## 2. Единый проект Backend (структура по образцу `YP_API`) и Frontend

После рефакторинга весь backend находится в **одном проекте `Admissions.Api`** (тесты и промежуточные библиотеки удалены), а его папки и классы организованы по шаблону `YP_API`:

```text
up01/
├── Admissions.sln                     # Решение с единственным проектом Admissions.Api
├── Admissions.Api/                    # Единый ASP.NET Core 8 Web API + wwwroot
│   ├── Configurations/                # EntityConfigurations.cs (Fluent API конфигурации 3НФ таблиц)
│   ├── Controllers/                   # BaseApiController + 13 REST-контроллеров
│   │   ├── AuthController.cs          # Регистрация (2FA), логин (без 2FA), admin-token, api-tokens, role-tokens
│   │   ├── UsersController.cs         # GET /api/users (пользователи + passwordHash)
│   │   ├── StudentsController.cs      # verify-dormitory, students, candidates, {id}/group, {id}/dormitory
│   │   ├── DormitoryController.cs     # Заявки на общежитие (my, requests, status)
│   │   ├── GroupsController.cs        # CRUD групп + GET {id}/students + POST {id}/enroll (зачисление в группу)
│   │   ├── ApplicationsController.cs  # Заявления, статусы, ApplicationEnrollments, рейтинг
│   │   ├── ApplicantsController.cs    # Профиль и Dashboard абитуриента
│   │   ├── DocumentsController.cs     # Загрузка/просмотр/проверка файлов
│   │   ├── OcrController.cs           # Распознавание и подтверждение полей документов
│   │   ├── ProgramsController.cs      # Образовательные программы (3НФ)
│   │   ├── SubjectsController.cs      # Справочник специальностей
│   │   ├── OrganizationsController.cs # Образовательные организации
│   │   └── AdminController.cs         # Статистика, управление пользователями, 1-клик make-admin, настройки
│   ├── Data/                          # AdmissionsDbContext, AdmissionsDbContextFactory, DbSeeder, Migrations/
│   ├── Exceptions/                    # ApiException и ExceptionHandlingMiddleware
│   ├── Extensions/                    # ClaimsPrincipalExtensions
│   ├── Helpers/                       # CommonModels (ApiErrorResponse, PagedResult), DomainMappers, ApiTokenAuthenticationHandler, StandardErrorResponsesOperationFilter
│   ├── Interfaces/                    # IAdmissionsDbContext, IRepository<T>, IServiceInterfaces
│   ├── Models/                        # DomainEnums, UserEntities, AdmissionEntities + Models/Dtos/*
│   ├── Repositories/                  # Repository<T> (универсальный репозиторий EF Core)
│   ├── Services/                      # DependencyInjection, GroupEnrollmentService, AuthSecurityServices, LocalFileStorageService, OCR (Tesseract, PdfTextExtractor, OpenAiStructuringService, ocr_runner.py)
│   ├── Properties/                    # launchSettings.json (порт 5080)
│   ├── wwwroot/                       # Собранный React-фронтенд
│   └── Program.cs                     # Конвейер HTTP, SmartAuth, Swagger UI, авто-миграции и Seed
├── admissions-client/                 # Frontend: React 18 + TypeScript + Vite + Tailwind CSS (упрощённый плоский стиль)
└── docs/                              # Документация системы, REST API и Taiga
```

### Как взаимодействуют Frontend и Backend

1. **Frontend (`admissions-client`)**:
   - Минималистичный плоский интерфейс (`#fafafa` фон, белые карточки без тяжёлых теней, чёткая шапка с нижней синей полосой активной вкладки, компактная главная страница).
   - Клиент работает исключительно через HTTP-клиент `src/lib/apiClient.ts`, который подставляет токен из `localStorage` в заголовок `Authorization: Bearer <token>` и обрабатывает единый формат ошибок `ApiErrorResponse`.
   - При продакшн-сборке (`npm run build`) статика копируется в `Admissions.Api/wwwroot` — поэтому сервер **самодостаточно раздаёт и UI (`/`), и API (`/api/*`), и Swagger (`/swagger`) на одном порту `5080`**.
2. **Backend (`Admissions.Api`)**:
   - На старте (`Program.cs`) автоматически создаёт БД `admissions_db` в Open Server MySQL (если её нет), применяет все миграции EF Core из `Data/Migrations/` и запускает `DbSeeder`.
   - Входящий запрос проходит через `ExceptionHandlingMiddleware` → `SmartAuth` (`UseAuthentication`) → `UseAuthorization` → нужный Controller → EF Core `AdmissionsDbContext` / `GroupEnrollmentService` → MySQL.

---

## 3. Как работают все виды токенов (JWT, 2FA, API-токены и токены ролей)

```mermaid
flowchart LR
    Reg["Регистрация (POST /api/auth/register)"] -->|"6-значный код (SMTP/Dev)"| V2["Подтверждение (POST /api/auth/verify-2fa)"]
    V2 -->|"JWT 24 часа"| Client["Клиент / Браузер"]
    Login["Вход (POST /api/auth/login или /admin-token)"] -->|"Без 2FA -> JWT 24 часа"| Client
    Master["Мастер-токен (.env ApiAuth:MasterToken)"] -->|"Никогда не истекает"| Smart["SmartAuth Middleware"]
    DbTok["API-токен БД (API-..., табл. ApiTokens)"] -->|"Никогда не истекает (до отзыва)"| Smart
    Client -->|"Authorization: Bearer <jwt>"| Smart
    RoleTok["Суточный токен роли (RT-..., 24ч)"] -->|"POST /api/auth/apply-role-token"| NewJwt["Смена роли в БД + новый JWT"]
```

1. **Регистрация и 2FA-код (только при регистрации)**:
   - `POST /api/auth/register` создаёт `User` с `EmailConfirmed = false` и запись в `TwoFactorCodes` со сроком 5 минут.
   - При включённом SMTP (`Smtp__Enabled=true`) код отправляется на email; иначе выводится в лог и `devCodeHint`.
   - `POST /api/auth/verify-2fa` проверяет код (до 5 попыток), ставит `EmailConfirmed = true` и выдаёт **JWT-токен на 24 часа**.
2. **Обычный вход и упрощённый админ-вход (`JWT 24 ч`)**:
   - `POST /api/auth/login`, `POST /api/auth/token`, `POST /api/auth/admin-token` проверяют `PBKDF2`-хэш пароля **без 2FA-кода** и сразу выдают HMAC-SHA256 JWT сроком `Jwt:ExpirationMinutes = 1440` (24 часа) с claims `sub`, `email`, `role`, `name`, `jti`.
3. **Неистекающие API-токены (схема `SmartAuth` + `ApiTokenAuthenticationHandler`)**:
   - `SmartAuth` проверяет каждый запрос:
     - Если передан заголовок **`X-Api-Key`** ИЛИ токен в **`Authorization: Bearer <token>`** не является 3-сегментным JWT (или совпадает с мастер-токеном), запрос передаётся в `ApiTokenAuthenticationHandler`.
     - **Вариант 1 — Мастер-токен (`.env` / `ApiAuth:MasterToken`)**: сравнивается в постоянном времени (`CryptographicOperations.FixedTimeEquals`); при совпадении запрос сразу авторизуется с ролью `Admin`.
     - **Вариант 2 — Постоянный токен из таблицы `ApiTokens`** (формат `API-...`): выпускается в админке («Токены и API») или через `POST /api/auth/api-tokens`, не имеет срока действия, обновляет `LastUsedAt` при каждом запросе и работает до явного отзыва (`DELETE /api/auth/api-tokens/{id}`).
   - Если токен является стандартным 3-сегментным JWT, запрос проверяется стандартным `JwtBearer`.
4. **Суточные токены назначения роли (`RoleTokens`, 24 часа)**:
   - Администратор выпускает токен `RT-...` (`POST /api/auth/admin/role-tokens`), пользователь активирует его через `POST /api/auth/apply-role-token` (или кнопку «Токен роли» в шапке сайта) — его роль в таблице `Users` обновляется на `Officer`/`Admin` и выдаётся свежий 24ч JWT.

---

## 4. Зачисление студентов в учебную группу

Зачислить абитуриента или перевести студента в учебную группу можно двумя способами:
1. **Через прямое зачисление в группу** (`GroupEnrollmentService`):
   - `POST /api/groups/{groupId}/enroll` с телом `{ "applicantId": 1, "comment": "..." }`;
   - `PUT /api/students/{applicantId}/group` с телом `{ "groupId": 1, "comment": "..." }`;
   - в веб-интерфейсе: вкладка **«Статусы и группы»** в панели сотрудника комиссии (`OfficerDashboardPage`) и вкладка **«Группы и специальности»** в панели администратора (`AdminDashboardPage`).
   - При вызове обновляется/создаётся запись в `ApplicationEnrollments` (`Status = Enrolled`, `GroupId = groupId`), статус заявления переводится в `Enrolled`, пишется аудит в `ApplicationHistory`, а у абитуриента выставляется **`Applicants.IsStudent = true`**.
2. **Через обработку конкретного заявления**: `PATCH /api/applications/{id}/enrollment` или `PATCH /api/applications/{id}/status` со статусом `Enrolled` и указанием `groupId`.

---

## 5. Запуск проекта

1. Запустите **Open Server Panel** (модуль **MySQL**, `127.0.0.1:3306`, `root`, без пароля).
2. Откройте **`Admissions.sln`** в **Visual Studio 2022** и нажмите **`F5`** (единственный проект — `Admissions.Api`).
3. Адреса:
   - Веб-приложение: `http://localhost:5080/`
   - Swagger UI: `http://localhost:5080/swagger`
4. Спецификация всех эндпоинтов и кодов ошибок: [API_DOCUMENTATION.md](API_DOCUMENTATION.md).
