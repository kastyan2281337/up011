# Документация REST API ИС «Электронная приёмная абитуриентов»

Базовый URL: `http://localhost:5080`  
Swagger UI (интерактивная документация): `http://localhost:5080/swagger`

---

## 1. Единый формат ошибок API и коды ответов Swagger

Все ошибки (`400`, `401`, `403`, `404`, `409`, `500`) возвращаются в единой схеме **`ApiErrorResponse`**:

```json
{
  "statusCode": 403,
  "errorCode": "not_a_student",
  "message": "Пользователь не зачислен в студенты (IsStudent = false).",
  "errors": null
}
```

| HTTP-код | Значение | Типовые `errorCode` |
|---|---|---|
| `200 OK` | Успешный запрос / обновление / вход | — |
| `201 Created` | Успешное создание ресурса / шаг 1 регистрации | — |
| `204 No Content` | Успешное удаление | — |
| `400 Bad Request` | Ошибка валидации полей DTO или некорректные параметры | `validation_error`, `comment_required`, `not_a_student` |
| `401 Unauthorized` | Неверный логин/пароль или отсутствует/просрочен Bearer JWT | `invalid_credentials`, `unauthorized`, `invalid_2fa_code` |
| `403 Forbidden` | Недостаточно прав, не подтверждён email или абитуриент ещё не студент | `forbidden`, `account_disabled`, `email_not_confirmed`, `not_a_student` |
| `404 Not Found` | Запись не найдена в БД | `student_not_found`, `group_not_assigned`, `role_token_not_found` |
| `409 Conflict` | Дубликат записи или неверный статус/повторное использование токена | `email_exists`, `dormitory_request_pending`, `role_token_already_used` |
| `500 Internal Server Error` | Внутренняя непредвиденная ошибка сервера | `internal_server_error` |

---

## 2. Авторизация, 2FA (только при регистрации) и токены на 24 часа

| Метод | Маршрут | Доступ | Назначение | Коды ответа |
|---|---|---|---|---|
| `POST` | `/api/auth/register` | `AllowAnonymous` | Шаг 1 регистрации: создаёт абитуриента (`EmailConfirmed=false`), хэширует пароль PBKDF2, отправляет 6-значный код на почту | `201`, `400`, `409` |
| `POST` | `/api/auth/verify-2fa` | `AllowAnonymous` | Шаг 2 регистрации: проверяет 6-значный код, подтверждает email и выдаёт JWT на 24 часа (`1440` мин) | `200`, `400`, `401`, `403` |
| `POST` | `/api/auth/resend-2fa` | `AllowAnonymous` | Повторная отправка кода подтверждения регистрации | `200`, `401` |
| `POST` | `/api/auth/login` | `AllowAnonymous` | Прямой вход по email и паролю **без кода 2FA**; сразу выдаёт JWT на 24 часа | `200`, `400`, `401`, `403` |
| `POST` | `/api/auth/token` | `AllowAnonymous` | Упрощённая выдача суточного (24ч) JWT-токена для админки, Swagger и интеграций (без 2FA) | `200`, `400`, `401`, `403` |
| `POST` | `/api/auth/admin/role-tokens` | `Admin` | Выпуск суточного (24ч) токена назначения роли (`Officer`, `Admin`, `Applicant`) | `201`, `400`, `401`, `403` |
| `GET` | `/api/auth/admin/role-tokens` | `Admin` | Список последних 50 выпущенных токенов ролей | `200`, `401`, `403` |
| `POST` | `/api/auth/apply-role-token` | `Authorize` | Активация токена пользователем: присваивает указанную роль в БД и выдаёт обновлённый 24ч JWT | `200`, `400`, `401`, `404`, `409` |
| `GET` | `/api/auth/me` | `Authorize` | Профиль текущего авторизованного пользователя | `200`, `401`, `404` |

### Пример: выпуск и применение суточного токена роли
1. Админ вызывает `POST /api/auth/admin/role-tokens` с `{ "targetRole": "Officer" }` → получает `{ "token": "RT-...", "expiresAt": "...+24h" }`.
2. Пользователь вызывает `POST /api/auth/apply-role-token` с Bearer JWT и `{ "token": "RT-..." }` → его роль в таблице `Users` меняется на `Officer` (создаётся профиль в `Employees`), а в ответ приходит новый 24ч JWT с обновлённым `Role`-claim.

---

## 3. Студенты и интеграция с общежитием (`/api/students`)

### 3.1. Проверка студента и проживания в общежитии по логину и паролю
- **`POST /api/students/verify-dormitory`** (`AllowAnonymous`)
- Запрос:
  ```json
  {
    "email": "ivanov@applicant.local",
    "password": "Applicant123!"
  }
  ```
- Ответ `200 OK` (если логин/пароль верны и `Applicants.IsStudent == true`):
  ```json
  {
    "id": 1,
    "fullName": "Иванов Артём Дмитриевич",
    "livesInDormitory": true
  }
  ```
- Ошибки: `401` (`invalid_credentials`), `403` (`not_a_student` если абитуриент ещё не зачислен в студенты).

### 3.2. Получение названия и ID группы по ID студента
- **`GET /api/students/{id}/group`** (`Authorize(Roles = "Officer,Admin")`)
- Ответ `200 OK`:
  ```json
  {
    "studentId": 1,
    "groupId": 1,
    "groupName": "ИСП-11",
    "subjectCode": "09.02.07",
    "subjectName": "Информационные системы и программирование",
    "admissionYear": 2026,
    "course": 1
  }
  ```
- Ошибки: `401`, `403` (`not_a_student`), `404` (`student_not_found`, `group_not_assigned`).

### 3.3. Все студенты и студенты, проживающие в общежитии
- **`GET /api/students`** (`Authorize(Roles = "Officer,Admin")`) — список всех зачисленных студентов (`IsStudent == true`).
- **`GET /api/students/dormitory`** (`Authorize(Roles = "Officer,Admin")`) — список всех студентов с `IsStudent == true && LivesInDormitory == true`.
- **`PATCH /api/students/{id}/dormitory`** (`Authorize(Roles = "Officer,Admin")`) — изменение флага `LivesInDormitory` (`400` если абитуриент не является студентом).

---

## 4. Заявки на получение места в общежитии (`/api/dormitory`)

| Метод | Маршрут | Доступ | Назначение | Коды ответа |
|---|---|---|---|---|
| `GET` | `/api/dormitory/my` | `Applicant` | Список заявок текущего пользователя на общежитие | `200`, `401`, `404` |
| `POST` | `/api/dormitory/requests` | `Applicant` | Подача формы заявки (`preferredRoomType`, `hasBenefit`, `comment`) | `201`, `400`, `409` |
| `GET` | `/api/dormitory/requests` | `Officer,Admin` | Все заявки на общежитие (фильтр `?status=Pending|Approved|Rejected`) | `200`, `401`, `403` |
| `PATCH` | `/api/dormitory/requests/{id}/status` | `Officer,Admin` | Одобрение/отклонение заявки; при одобрении и `IsStudent=true` устанавливается `LivesInDormitory=true` | `200`, `400`, `404` |

---

## 5. Основные таблицы БД (MySQL 8.0, 3НФ)

| Таблица | Назначение | Ключевые поля |
|---|---|---|
| `Users` | Учётные записи | `Id`, `Email`, `PasswordHash` (`PBKDF2`), `Role`, `IsActive`, `EmailConfirmed` |
| `RoleTokens` | Суточные токены ролей | `Id`, `Token`, `TargetRole`, `IssuedByUserId`, `ExpiresAt`, `IsUsed`, `UsedByUserId` |
| `TwoFactorCodes` | Коды подтверждения регистрации | `Id`, `UserId`, `ChallengeToken`, `Code`, `ExpiresAt`, `IsUsed`, `Attempts` |
| `Applicants` | Персональные данные и статусы | `Id`, `UserId`, ФИО, контакты, **`IsStudent`**, **`LivesInDormitory`** |
| `ApplicantDocumentsData` | Паспорт, СНИЛС, аттестат и база 9–11 кл. (`1:1`) | `Id`, `ApplicantId`, `Snils`, `Passport*`, `StudyBaseId`, `Certificate*`, `AverageCertificateScore` |
| `DormitoryRequests` | Заявки на место в общежитии | `Id`, `ApplicantId`, `PreferredRoomType`, `HasBenefit`, `Status`, `ReviewedByUserId` |
| `Subjects` | Справочник специальностей | `Id`, `Code`, `Name` |
| `Groups` | Учебные группы | `Id`, `Name`, `SubjectId` (FK), `AdmissionYear`, `Course` |
| `Programs` | Программы обучения (3НФ) | `Id`, `OrganizationId`, `SubjectId`, `EducationLevelId`, `StudyBaseId`, `EducationFormId`, `EducationBasisId` |
| `ApplicationEnrollments` | Статусы заявлений и зачисление | `Id`, `ApplicationId`, `ApplicantId`, `ProgramId`, `Status` (`Submitted`/`Accepted`/`Rejected`/`Enrolled`), `GroupId` |
