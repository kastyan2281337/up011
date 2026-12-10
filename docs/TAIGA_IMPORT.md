# Импорт задач проекта в Taiga

На текущем рабочем окружении API-ключ и доступы к серверу Taiga не настроены, поэтому структура задач подготовлена локально в виде файлов:

- `docs/taiga-tasks.json` — полная иерархия эпиков и подзадач (включая все 13 направлений из ТЗ).
- `docs/taiga-tasks.csv` — табличный формат для ручного/скриптового импорта User Stories / Tasks.

## Как загрузить в Taiga (веб-интерфейс или API)

### Вариант 1: Через Taiga JSON Project Importer (Admin → Project Export / Import)
1. Войдите в Taiga под администратором пространства.
2. Откройте настройки проекта или создайте новый проект (Kanban/Scrum).
3. При использовании API импорта или кастомного скрипта используйте `docs/taiga-tasks.json`.

### Вариант 2: Импорт CSV через скрипт Taiga REST API
1. Получите auth token через `POST https://<your-taiga-host>/api/v1/auth` с `username` и `password`.
2. Узнайте `project` ID (`GET /api/v1/projects/by_slug?slug=<project-slug>`).
3. Для каждой строки `docs/taiga-tasks.csv` отправьте `POST /api/v1/userstories`:
```json
{
  "project": 1,
  "subject": "Название задачи",
  "description": "Описание задачи",
  "tags": ["backend", "spo"]
}
```
4. При необходимости привяжите эпики (`POST /api/v1/epics` и `POST /api/v1/epics/{id}/related_userstories`).
