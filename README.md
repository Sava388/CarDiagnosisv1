# Car Diagnosis — «Диагноз»

Игра-симулятор автомастерской: игрок осматривает машину клиента, проверяет узлы, находит неисправность и ремонтирует её. Команда **«Резонанс»**, Talent ID **52594**.

> Версия **RC3A** — версия для проверки, не финальная 1.0.

## Требования

- Unity **6000.3.28f1**
- Universal Render Pipeline 17.3.0
- Input System 1.20.1
- Для игры: Windows, GTX 1660 Super или выше, 8 ГБ ОЗУ. Цель: не менее 30 FPS.

## Как запустить из исходников

1. Установи Unity 6000.3.28f1 через Unity Hub.
2. Склонируй репозиторий:https://github.com/Sava388/CarDiagnosisv1.git
3. В Unity Hub: Add → Add project from disk → выбери папку проекта.
4. Дождись импорта и компиляции (первый раз это занимает несколько минут).
5. Меню **Tools → Diagnoz → Create Workshop Scene (RC2)**.
6. Нажми **Play**.

Готовая сцена RC2 не требует пересоздания: интерфейс заказа строится при запуске. Папка `Assets/Diagnoz/Generated` в репозиторий не входит и создаётся генератором.

## Как играть

Управление: одна мышь, включая меню и обучение. Клавиатура может дублировать действия. Подробнее: [`Documentation/CONTROLS.md`](Documentation/CONTROLS.md).

Прохождение демо занимает около 10 минут.

## Тесты

Window → General → Test Runner → вкладка **EditMode** → Run All. Заявлено 44 теста, их нужно запустить при первой проверке.

## Данные и добавление заказов

- Каталог заказов: `Assets/StreamingAssets/CarDiagnosis/orders.json` (5 заказов: 4 диагностических и шиномонтаж).
- Резервный каталог: `Assets/Diagnoz/Resources/CarDiagnosis/DefaultCatalog.json`.
- Образцы: `CatalogExamples/`.
- Как добавить заказ без правки C#: [`Documentation/ADD_ORDER.md`](Documentation/ADD_ORDER.md).

## Документация

| Файл | Содержание |
|---|---|
| `Documentation/README_START.md` | Быстрый старт |
| `Documentation/USER_CHECK.md` | Чек-лист проверки |
| `Documentation/CONTROLS.md` | Управление |
| `Documentation/CHANGELOG.md` | Изменения |
| `Documentation/KNOWN_ISSUES.md` | Ограничения и что проверено |
| `Documentation/THIRD_PARTY_ASSETS.md` | Сторонние ресурсы |

Документы прошлых этапов (`README_SUBMISSION.md`, `README_RU.md`, `FILES_STATUS.md`, файлы `*RC1*`, `AUDIT_AND_PLAN_1.0.md`, `USER_CHECK_15MIN.md`) оставлены для истории.

## Билд

Windows-билд: https://drive.google.com/file/d/1DDDiY0jwOu7c0XmrMI9Q8xOc9ROJeS5X/view?usp=sharing

## Лицензии

Лицензии сторонних ресурсов лежат в `Licenses/` и описаны в `Documentation/THIRD_PARTY_ASSETS.md`.