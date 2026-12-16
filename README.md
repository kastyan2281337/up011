# Информационная система «Электронная приёмная абитуриентов» (СПО РФ)

Полноценная клиент-серверная информационная система для автоматизации приёма абитуриентов в образовательные организации среднего профессионального образования (СПО: колледжи и техникумы Российской Федерации).

Проект настроен на запуск **из коробки** в **Visual Studio (одной кнопкой `F5`)** при запущенном **Open Server Panel (MySQL / MariaDB)**: при первом старте приложение автоматически создаёт базу данных `admissions_db`, накатывает миграции EF Core, заполняет тестовые данные и открывает готовый веб-интерфейс + Swagger UI.

---

## 1. Основные возможности

- **Абитуриент**:
  - Регистрация и JWT-авторизация;
  - Личный кабинет (Dashboard) с процентом заполненности анкеты, статусами заявлений и документов;
  - Персональная анкета с полями РФ СПО: ФИО, дата рождения, пол, телефон, email, адрес, **СНИЛС**, паспортные данные, база образования (**9 или 11 классов**), номер/дата выдачи и **средний балл аттестата**;
  - Справочник организаций и специальностей СПО с фильтрацией по организации, базе образования, форме и основе обучения (бюджет / платное);
  - Подача заявлений на несколько специальностей с расстановкой **приоритетов** и отметкой об **оригинале аттестата**;
  - Загрузка документов (`PDF`, `PNG`, `JPG`, `JPEG`) — паспорта, аттестата, СНИЛС, медсправки `086/у`, фото — и прикрепление уже загруженных документов из библиотеки к другим заявлениям в один клик;
  - Запуск **OCR-распознавания** (Tesseract OCR `rus+eng` + встроенный разбор текстовых PDF), просмотр извлечённого текста и уверенности распознавания, ручная корректировка, авторасчёт среднего балла по оценкам аттестата и подтверждение с автозаполнением анкеты;
  - Отслеживание статусов (`Черновик`, `Отправлено`, `На проверке`, `Требуются исправления`, `Принято`, `Отклонено`), замечаний комиссии, истории изменений и **конкурсного рейтинга СПО**.
- **Сотрудник приёмной комиссии**:
  - Таблица заявлений с поиском (включая регистронезависимую кириллицу), фильтрацией, сортировкой и пагинацией;
  - Предпросмотр загруженных файлов, проверка OCR-данных, подтверждение или отклонение документов с комментариями;
  - Ручная смена статуса заявления (AI не принимает решений о зачислении) с историей (`ApplicationHistory`);
  - Статистика приёма и конкурсные списки СПО.
- **Администратор**:
  - Сводная статистика по кампании, специальностям и общежитию;
  - CRUD образовательных организаций, специальностей СПО (`Subjects`), учебных групп (`Groups`) и программ (`Programs`);
  - Управление пользователями, создание сотрудников, **назначение прав администратора в 1 клик** («Сделать админом»);
  - Выпуск/отзыв **неистекающих API-токенов** (`Bearer` / `X-Api-Key`), просмотр мастер-токена и выпуск **суточных токенов ролей**;
  - Системные настройки приёмной кампании.

---

## 2. Архитектура и стек технологий

### Backend (.NET 8 — единый проект `Admissions.Api`, структура по образцу `YP_API`)
Весь backend объединён в одном проекте **`Admissions.Api`** (тесты и лишние проекты удалены):
- **`Models/` и `Models/Dtos/`** — доменные сущности (`User`, `ApiToken`, `RoleToken`, `TwoFactorCode`, `Applicant`, `ApplicantDocumentsData`, `DormitoryRequest`, `Employee`, `EducationalOrganization`, `Subject`, `StudentGroup`, `StudyProgram`, справочники 3НФ, `Application`, `ApplicationEnrollment`, `Document`, `RecognizedData`, `ApplicationHistory`, `SystemSetting`), перечисления и DTO для Swagger UI.
- **`Interfaces/` и `Repositories/`** — интерфейсы (`IAdmissionsDbContext`, `IRepository<T>`, `IPasswordHasher`, `IEmailSender`, `IJwtTokenGenerator`, `IOcrService`) и универсальный репозиторий `Repository<T>`.
- **`Data/` и `Configurations/`** — `AdmissionsDbContext` (EF Core 8 + **Pomelo.EntityFrameworkCore.MySql 8.0**, схема приведена к 3НФ), Fluent API конфигурации, миграции EF Core (`Data/Migrations`) и `DbSeeder`.
- **`Services/`** — бизнес-сервисы: `GroupEnrollmentService` (зачисление студентов в группы), `Pbkdf2PasswordHasher`, `SmtpEmailSender`, `JwtTokenGenerator`, `LocalFileStorageService`, OCR (`TesseractOcrService`, `ocr_runner.py` с EasyOCR/RapidOCR, `PdfTextExtractor`, `RussianDocumentFieldExtractor`, опциональный `OpenAiStructuringService`).
- **`Controllers/`** — `BaseApiController` и 13 REST-контроллеров (`Auth`, `Users`, `Students`, `Dormitory`, `Applicants`, `Organizations`, `Subjects`, `Groups`, `Programs`, `Applications`, `Documents`, `Ocr`, `Admin`).
- **`Helpers/` и `Exceptions/`** — `ApiTokenAuthenticationHandler` (бессрочные токены `Bearer` и `X-Api-Key`), `StandardErrorResponsesOperationFilter`, `DomainMappers`, `ApiErrorResponse`, `ExceptionHandlingMiddleware`.
- **`wwwroot/`** — встроенная раздача собранного React-фронтенда.

### Frontend (`admissions-client`)
- **React 18**, **TypeScript 5.9**, **Vite 6**, **Tailwind CSS 3**, **Lucide Icons**.
- Упрощённый минималистичный интерфейс в плоском светлом стиле (по типу портала госуслуг/учебного сервиса: чистый белый/светло-серый фон `#fafafa`, компактная главная страница, отсутствие теней и лишнего шума), взаимодействие с backend исключительно через REST API (`src/lib/apiClient.ts`).
- Готовая сборка помещена в `Admissions.Api/wwwroot`, поэтому при клонировании на новом компьютере не требуется даже запускать Node.js отдельно.

### База данных
- **MySQL 8.0 / MariaDB 10.x** (Open Server Panel), EF Core Migrations (`InitialCreate`).

---

## 3. Быстрый запуск в техникуме («из коробки» одной кнопкой)

1. Установите/запустите **Open Server Panel** и убедитесь, что в настройках включён модуль **MySQL** (по умолчанию порт `3306`, пользователь `root`, пароль пустой — именно такие настройки уже прописаны в `Admissions.Api/appsettings.Development.json`).
2. Клонируйте репозиторий:
   ```bash
   git clone <URL-вашего-репозитория>
   cd up01
   ```
3. Откройте **`Admissions.sln`** в **Visual Studio 2022**.
4. Убедитесь, что запускаемым проектом выбран **`Admissions.Api`** (он стоит первым в решении) и нажмите **`F5`** (или кнопку **`▶ Web + Swagger (OpenServer MySQL)`**).

При запуске автоматически произойдёт следующее:
- Создастся база данных `admissions_db` в MySQL (если её ещё нет);
- Применятся все таблицы из миграции EF Core;
- Загрузится стартовый набор данных (2 организации, 6 специальностей СПО, админ, сотрудник и 3 абитуриента);
- Откроется браузер:
  - **Веб-приложение**: `http://localhost:5080/`
  - **Swagger UI**: `http://localhost:5080/swagger`

---

## 4. Настройка и разработка вручную (если нужно менять параметры)

### 4.1. Переменные окружения (`.env`)
При стандартной конфигурации Open Server (`127.0.0.1:3306`, `root`, без пароля) файл `.env` не обязателен. Если на вашем сервере задан пароль или другой порт:
```powershell
Copy-Item .env.example .env
```
И укажите строку подключения в `.env` (файл `.env` добавлен в `.gitignore` и не попадает в Git):
```env
ConnectionStrings__DefaultConnection=Server=127.0.0.1;Port=3306;Database=admissions_db;User=root;Password=ВАШ_ПАРОЛЬ;CharSet=utf8mb4;
```

### 4.2. Установка Tesseract OCR (`rus+eng`)
- Цифровые PDF извлекаются встроенным `PdfTextExtractor` без внешних утилит.
- Для распознавания изображений (`PNG`, `JPG`, `JPEG`) установите Tesseract OCR с русским языком:
  - **Windows**: `winget install UB-Mannheim.TesseractOCR` (отметьте Russian language при установке; путь по умолчанию `C:\Program Files\Tesseract-OCR\tesseract.exe`).
  - **Linux**: `sudo apt-get update && sudo apt-get install -y tesseract-ocr tesseract-ocr-rus tesseract-ocr-eng`.
- Если Tesseract не установлен, `GET /api/ocr/health` и интерфейс OCR корректно отображают диагностику и инструкцию без падения программы.

### 4.3. Пересборка Frontend (при изменении React-кода)
```powershell
cd admissions-client
npm install
npm run build
Copy-Item -Path dist\* -Destination ..\Admissions.Api\wwwroot\ -Recurse -Force
```
Для режима разработки фронтенда с hot-reload используйте **[start-frontend.bat](start-frontend.bat)** (`http://localhost:5173` с прокси на `:5080`).

### 4.4. Сборка проекта из CLI
```powershell
dotnet build Admissions.sln -c Release
```

### 4.5. Запуск в Docker
```bash
cp .env.example .env
docker compose up --build
```

---

## 5. Тестовые учётные записи (Seed)

| Роль | Email | Пароль | Описание |
|---|---|---|---|
| **Admin** | `admin@admissions.local` | `Admin123!` | Администратор системы |
| **Officer** | `officer@admissions.local` | `Officer123!` | Сотрудник приёмной комиссии |
| **Applicant** | `ivanov@applicant.local` | `Applicant123!` | Иванов А.Д. (9 кл., 4.82, 2 заявления) |
| **Applicant** | `smirnova@applicant.local` | `Applicant123!` | Смирнова А.С. (9 кл., 4.55, 1 заявление) |
| **Applicant** | `kuznetsov@applicant.local` | `Applicant123!` | Кузнецов М.О. (11 кл., 4.20, статус «Требуются исправления») |

---

## 6. Документация, REST API, Общежитие и Swagger UI

- **Полная документация системы** (архитектура, процессы СПО, роли, БД 3НФ, бессрочные API-токены, OCR): **[docs/DOCUMENTATION.md](docs/DOCUMENTATION.md)**.
- **Документация REST API** (эндпоинты, DTO-схемы, коды ошибок `ApiErrorResponse` `400/401/403/404/409/500`, суточные и бессрочные токены): **[docs/API_DOCUMENTATION.md](docs/API_DOCUMENTATION.md)**.

Все методы и DTO-схемы доступны в Swagger UI по адресу `http://localhost:5080/swagger`:
- `/api/auth` (`register` с 2FA-кодом, `verify-2fa`, `resend-2fa`, `login`/`token`/`admin-token` без 2FA на 24 часа, `api-tokens` + `api-tokens/master` бессрочные токены, `admin/role-tokens`, `apply-role-token`, `logout`, `me`)
- `/api/users` (`GET /api/users` — все пользователи с `passwordHash` для `Officer,Admin` и неистекающих API-токенов)
- `/api/students` (`verify-dormitory`, `GET /api/students`, `GET /api/students/candidates`, `GET /api/students/dormitory`, `GET /api/students/{id}/group`, `PUT /api/students/{id}/group`, `PATCH /api/students/{id}/dormitory`)
- `/api/dormitory` (`my`, `requests`, `PATCH requests/{id}/status`)
- `/api/applicants` (`profile`, `dashboard`)
- `/api/organizations` (`GET`, `POST`, `PUT`, `DELETE`)
- `/api/subjects` (`GET`, `POST`, `PUT`, `DELETE`)
- `/api/groups` (`GET`, `POST`, `PUT`, `DELETE`, `GET /{id}/students`, `POST /{id}/enroll`)
- `/api/programs` (`GET` с фильтрами, `POST`, `PUT`, `DELETE`)
- `/api/applications` (`my`, `enrollments`, `POST`, `PUT`, `submit`, `DELETE`, поиск/фильтры/пагинация для комиссии, `status`, `enrollment`, `ranking`)
- `/api/documents` (`my-library`, `upload`, `attach-existing`, `file`, `DELETE`, `verify`)
- `/api/ocr` (`health`, `recognize`, `GET`, `confirm`)
- `/api/admin` (`stats`, `users`, `employees`, `users/{id}/make-admin`, `settings`)

---

## 7. Локальный ИИ (LM Studio) и OpenAI API

- Подробный гайд по запуску **LM Studio** с локальной Vision/OCR-моделью (`Qwen2.5-VL`, перенос моделей на диск `D:`, локальный сервер `:1234`, промпты): **[LM_STUDIO_OCR_GUIDE.md](LM_STUDIO_OCR_GUIDE.md)**.
- Настройка 2FA-почты (**требуется только при регистрации**, вход без повторного кода): в `.env` задайте `Smtp__Enabled=true`, `Smtp__Host`, `Smtp__Port`, `Smtp__Username`, `Smtp__Password` (при `Smtp__Enabled=false` код выводится в Dev-подсказке и логах сервера).

По умолчанию внешний AI отключён. Для включения:
```env
OpenAI__Enabled=true
OpenAI__ApiKey=sk-ваш-ключ
OpenAI__Model=gpt-4o-mini
```
Данные отправляются во внешний API **только** при явном согласии пользователя в интерфейсе (`allowExternalAiConsent: true`).

---

## 8. Git и Taiga

- Ветки Git: `main` (стабильный релиз), `develop` (основная разработка), `feature/*`.
- Для публикации на GitHub:
  ```bash
  git remote add origin https://github.com/<your-account>/<your-repo>.git
  git push -u origin main
  git push -u origin develop
  ```
- Задачи для импорта в Taiga: [`docs/taiga-tasks.json`](docs/taiga-tasks.json), [`docs/taiga-tasks.csv`](docs/taiga-tasks.csv), [`docs/TAIGA_IMPORT.md`](docs/TAIGA_IMPORT.md).
