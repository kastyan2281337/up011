# Информационная система «Электронная приёмная абитуриентов» (СПО РФ)

Полноценная клиент-серверная информационная система для автоматизации приёма абитуриентов в образовательные организации среднего профессионального образования (СПО: колледжи и техникумы Российской Федерации).

---

## 1. Основные возможности

Система автоматизирует полный цикл приёмной кампании СПО (с учётом правил приёма в РФ):
- **Абитуриент**:
  - Регистрация и JWT-авторизация;
  - Личный кабинет (Dashboard) с процентом заполненности анкеты, статусами заявлений и документов;
  - Персональная анкета с полями РФ СПО: ФИО, дата рождения, пол, телефон, email, адрес, **СНИЛС**, паспортные данные, база образования (**9 или 11 классов**), номер/дата выдачи и **средний балл аттестата**;
  - Просмотр справочника организаций и специальностей СПО с фильтрацией по организации, базе образования, форме и основе обучения (бюджет / платное);
  - Подача заявлений на несколько специальностей с расстановкой **приоритетов** и отметкой об **оригинале аттестата**;
  - Загрузка документов (`PDF`, `PNG`, `JPG`, `JPEG`) — паспорта, аттестата, СНИЛС, медсправки `086/у`, фото — и прикрепление уже загруженных документов из библиотеки к другим заявлениям в один клик;
  - Запуск **OCR-распознавания** (Tesseract OCR `rus+eng` + встроенный разбор текстовых PDF), просмотр извлечённого текста и уверенности распознавания, ручная корректировка, авторасчёт среднего балла по оценкам аттестата и подтверждение с автозаполнением анкеты;
  - Отслеживание статусов (`Черновик`, `Отправлено`, `На проверке`, `Требуются исправления`, `Принято`, `Отклонено`), замечаний комиссии, истории изменений и **конкурсного рейтинга СПО**.
- **Сотрудник приёмной комиссии**:
  - Просмотр всех заявлений с поиском (включая регистронезависимый поиск на кириллице), фильтрацией, сортировкой и пагинацией;
  - Просмотр анкеты, предпросмотр файлов документов, проверка OCR-данных;
  - Подтверждение или отклонение документов с комментариями;
  - Ручная смена статуса заявления (AI не принимает решений о зачислении) и запись истории (`ApplicationHistory`);
  - Просмотр статистики приёма и конкурсных списков СПО.
- **Администратор**:
  - Сводная статистика по кампании и конкурсу на специальности;
  - CRUD образовательных организаций и специальностей СПО;
  - Управление пользователями и создание учётных записей сотрудников;
  - Системные настройки приёмной кампании (название, открытие/закрытие приёма, лимит заявлений, дата завершения приёма, требование подтверждения OCR).

---

## 2. Архитектура и стек технологий

### Backend (.NET 8 / Clean Architecture)
- **Admissions.Domain** — сущности (`User`, `Applicant`, `Employee`, `EducationalOrganization`, `StudyProgram`, `Application`, `Document`, `RecognizedData`, `ApplicationHistory`, `SystemSetting`) и перечисления.
- **Admissions.Application** — интерфейсы сервисов, DTO с DataAnnotations для Swagger, мапперы, `ApiException`, `PagedResult<T>`.
- **Admissions.Infrastructure** — `AdmissionsDbContext` (EF Core 8 + Npgsql PostgreSQL), конфигурации Fluent API, миграции EF Core, `DbSeeder`, хеширование паролей `BCrypt.Net-Next`, генерация JWT, файловое хранилище `LocalFileStorageService`, OCR (`TesseractOcrService`, `PdfTextExtractor`, `RussianDocumentFieldExtractor`, опциональный `OpenAiStructuringService`).
- **Admissions.Api** — ASP.NET Core 8 Web API, 8 REST-контроллеров, глобальный `ExceptionHandlingMiddleware`, CORS, **Swagger UI** (`/swagger`) с XML-документацией и JWT Bearer-авторизацией.
- **Admissions.Tests** — модульные и интеграционные тесты (`MSTest`) с проверкой реальной PostgreSQL.

### Frontend (`admissions-client`)
- **React 18**, **TypeScript 5.9**, **Vite 6**, **Tailwind CSS 3**, **Lucide Icons**.
- Светлая минималистичная тема (белый/светло-серый фон, синие и голубые акценты, адаптивная вёрстка).
- Взаимодействие с backend исключительно через REST API (`src/lib/apiClient.ts` с JWT Bearer-интерцептором).
- SPA-маршрутизация (`src/lib/router.tsx`). *Примечание: при сборке в автономной среде без доступа к `registry.npmjs.org` использованы локально кэшированные пакеты и встроенные типизированные модули; при желании в онлайн-среде можно установить `npm install react-router-dom axios`.*

### База данных
- **PostgreSQL** (протестировано на **PostgreSQL 18.4**), EF Core 8 Migrations (`InitialCreate`).

---

## 3. Структура каталогов

```text
up01/
├── Admissions.sln
├── Admissions.Domain/              # Сущности и перечисления предметной области
├── Admissions.Application/         # DTO, интерфейсы, валидации и общие мапперы
├── Admissions.Infrastructure/      # EF Core DbContext, миграции, PostgreSQL, BCrypt, JWT, OCR
├── Admissions.Api/                 # ASP.NET Core Web API, контроллеры, Swagger UI, Dockerfile
├── Admissions.Tests/               # Unit- и PostgreSQL-интеграционные тесты
├── admissions-client/              # React + TypeScript + Vite + Tailwind CSS клиент
├── docs/                           # Экспорт задач для Taiga (JSON/CSV) и инструкция
├── docker-compose.yml              # Docker-оркестрация (PostgreSQL + API + Frontend)
├── .env.example                    # Шаблон переменных окружения (без секретов)
└── README.md
```

---

## 4. Установка и запуск

### 4.1. Настройка PostgreSQL
1. Установите PostgreSQL (15–18) и создайте базу данных `admissions_db`:
   ```sql
   CREATE DATABASE admissions_db;
   ```
2. Скопируйте `.env.example` в `.env` (файл `.env` добавлен в `.gitignore` и не попадает в Git) и укажите реальный пароль PostgreSQL и секретный ключ `Jwt__Key` (минимум 32 символа):
   ```powershell
   Copy-Item .env.example .env
   ```

### 4.2. Установка Tesseract OCR (русский и английский языки)
Модуль OCR умеет:
1. **Извлекать текст из цифровых PDF** напрямую встроенным `PdfTextExtractor` (работает даже без установленного Tesseract).
2. **Распознавать изображения (PNG, JPG, JPEG)** через Tesseract OCR с языками `rus+eng`.

Если Tesseract не установлен, система не падает и выводит понятную диагностику в UI и через `GET /api/ocr/health`. Для полноценного распознавания изображений установите Tesseract:
- **Windows**:
  ```powershell
  winget install UB-Mannheim.TesseractOCR
  ```
  Во время установки выберите дополнительные языки **Russian (`rus`)**. Добавьте `C:\Program Files\Tesseract-OCR` в `PATH` или укажите путь к `tesseract.exe` в переменной `Ocr__TesseractExecutablePath` в `.env`.
- **Ubuntu / Debian**:
  ```bash
  sudo apt-get update && sudo apt-get install -y tesseract-ocr tesseract-ocr-rus tesseract-ocr-eng
  ```
- **Docker**: устанавливается автоматически в `Admissions.Api/Dockerfile`.

### 4.3. Настройка и запуск Backend (.NET 8)
```powershell
dotnet restore Admissions.sln
dotnet build Admissions.sln --no-restore
```
Применить миграции EF Core (при старте API миграции и seed-данные также применяются автоматически):
```powershell
dotnet ef database update --project Admissions.Infrastructure --startup-project Admissions.Api
```
Запуск Web API (по умолчанию `http://localhost:5080`):
```powershell
dotnet run --project Admissions.Api/Admissions.Api.csproj --urls http://localhost:5080
```
После запуска откройте **Swagger UI**: `http://localhost:5080/swagger`.

### 4.4. Настройка и запуск Frontend (`admissions-client`)
```powershell
cd admissions-client
npm install
npm run dev
```
Клиент откроется по адресу `http://localhost:5173` (прокси `/api` на `http://localhost:5080` настроен в `vite.config.ts`).

### 4.5. Запуск в Docker
```bash
cp .env.example .env
docker compose up --build
```
- Frontend: `http://localhost:5173`
- API и Swagger UI: `http://localhost:5080/swagger`

---

## 5. Тестовые учётные записи (Seed)

При первом запуске `DbSeeder` автоматически создаёт 2 организации, 6 специальностей СПО и следующие учётные записи:

| Роль | Email | Пароль | Описание |
|---|---|---|---|
| **Admin** | `admin@admissions.local` | `Admin123!` | Администратор системы |
| **Officer** | `officer@admissions.local` | `Officer123!` | Сотрудник приёмной комиссии |
| **Applicant** | `ivanov@applicant.local` | `Applicant123!` | Иванов А.Д. (9 кл., 4.82, 2 заявления) |
| **Applicant** | `smirnova@applicant.local` | `Applicant123!` | Смирнова А.С. (9 кл., 4.55, 1 заявление) |
| **Applicant** | `kuznetsov@applicant.local` | `Applicant123!` | Кузнецов М.О. (11 кл., 4.20, статус «Требуются исправления») |

---

## 6. Описание REST API и проверка в Swagger UI

Все 31 эндпоинт и 43 схемы DTO доступны и документированы в Swagger UI (`http://localhost:5080/swagger`):

- **Auth (`/api/auth`)**:
  - `POST /api/auth/register` — регистрация абитуриента
  - `POST /api/auth/login` — вход и получение JWT
  - `POST /api/auth/logout` — выход
  - `GET /api/auth/me` — текущий пользователь
- **Applicants (`/api/applicants`)**:
  - `GET /api/applicants/profile`, `PUT /api/applicants/profile` — анкета абитуриента
  - `GET /api/applicants/dashboard` — сводка личного кабинета
- **Organizations & Programs (`/api/organizations`, `/api/programs`)**:
  - `GET` (публично с фильтрами) и `POST`/`PUT`/`DELETE` (только `Admin`)
- **Applications (`/api/applications`)**:
  - `GET /api/applications/my`, `POST /api/applications`, `PUT /api/applications/{id}`, `POST /api/applications/{id}/submit`, `DELETE /api/applications/{id}`
  - `GET /api/applications` — таблица заявлений с поиском, фильтрами, сортировкой, пагинацией (`Officer`/`Admin`)
  - `GET /api/applications/{id}` — детальный просмотр анкеты, документов и истории
  - `PATCH /api/applications/{id}/status` — изменение статуса и добавление комментария (`Officer`/`Admin`)
  - `GET /api/applications/ranking` — конкурсный рейтинг СПО
- **Documents (`/api/documents`)**:
  - `GET /api/documents/my-library`, `POST /api/documents/upload`, `POST /api/documents/attach-existing`, `GET /api/documents/{id}/file`, `DELETE /api/documents/{id}`, `PATCH /api/documents/{id}/verify`
- **OCR / AI (`/api/ocr`)**:
  - `GET /api/ocr/health` — статус Tesseract, PDF и OpenAI
  - `POST /api/ocr/documents/{documentId}/recognize` — запуск распознавания (локально по умолчанию; внешний AI только при конфиге и `allowExternalAiConsent: true`)
  - `GET /api/ocr/documents/{documentId}` — получение результата
  - `POST /api/ocr/documents/{documentId}/confirm` — ручное подтверждение и подстановка в анкету
- **Admin (`/api/admin`)**:
  - `GET /api/admin/stats`, `GET /api/admin/users`, `POST /api/admin/employees`, `PUT /api/admin/users/{id}`, `GET /api/admin/settings`, `PUT /api/admin/settings`

---

## 7. Подключение внешнего AI API (OpenAI, опционально)

Система полностью работает без платных API. Если требуется дополнительное AI-структурирование текста через OpenAI:
1. В `.env` установите:
   ```env
   OpenAI__Enabled=true
   OpenAI__ApiKey=sk-ваш-ключ
   OpenAI__Model=gpt-4o-mini
   ```
2. В интерфейсе на странице «Проверка OCR» появится опция явного согласия пользователя. Документ передаётся в OpenAI **только** при одновременном включении настройки на сервере и отметке чекбокса согласия (`allowExternalAiConsent: true`).

---

## 8. Тестирование

Запуск модульных и интеграционных тестов (при запущенном PostgreSQL):
```powershell
dotnet test Admissions.sln --no-restore
```

---

## 9. Git и публикация в GitHub / Taiga

В локальном Git-репозитории настроены ветки:
- `main` — стабильная версия релиза;
- `develop` — основная ветка интеграции;
- `feature/*` — ветки разработки модулей (`feature/backend-architecture`, `feature/api-and-swagger`, `feature/frontend-client`, `feature/tests-and-verification`).

Для публикации в GitHub создайте пустой репозиторий на GitHub и выполните:
```bash
git remote add origin https://github.com/<your-account>/<your-repo>.git
git push -u origin main
git push -u origin develop
```

Задачи проекта подготовлены для импорта в Taiga в каталоге [`docs/`](docs/TAIGA_IMPORT.md) (`docs/taiga-tasks.json` и `docs/taiga-tasks.csv`).
