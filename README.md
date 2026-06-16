# WindowsFormsApp1 / CADability DXF Editor

Большой справочный README по проекту. Файл нужен как карта кода: где находится входная точка, какие сервисы отвечают за DXF, отображение, историю изменений, WebSocket-чат и Python-бэкенд для команд на естественном языке.

## Кратко о программе

Проект представляет собой Windows Forms приложение на .NET Framework 4.7.2 для просмотра и редактирования DXF-геометрии. Приложение читает DXF-файлы, превращает полилинии, окружности и подписи в связанные CAD-объекты, показывает их на собственной панели, позволяет выбирать, двигать, поворачивать, удалять объекты, менять их местами, сохранять результат обратно в DXF и откатывать изменения через историю.

В правую часть интерфейса встроен WebView2 с фронтендом `apps/aichat/dist`. Этот фронтенд общается с приложением через локальный WebSocket-сервер. Когда пользователь пишет команду в чат, C# часть экспортирует сцену в JSON и отправляет запрос в Python-сервис `OllamaFormatter`. Python-сервис обращается к Ollama, получает JSON-план действий, преобразует номера объектов в внутренние `handle` и возвращает команды обратно C# приложению.

## Основной поток работы

1. `Program.Main()` запускает Windows Forms приложение и создает `MainForm`.
2. `MainForm` строит интерфейс: область чертежа, меню, историю, WebView2 с чатом.
3. `IntegratedAppHost` настраивает переменные окружения и запускает Python-бэкенд `OllamaFormatter`, если порт `8000` еще не занят.
4. `WebSocketServer` слушает локальный порт для сообщений от фронтенда.
5. При открытии DXF `DxfIO.ReadAllData()` читает полилинии, окружности и тексты.
6. `GeometryService` преобразует данные DXF в CADability-геометрию.
7. `ObjectManager.BuildLinkedObjects()` связывает контуры с числовыми текстами внутри них.
8. `RenderService` рисует объекты на панели через координатные преобразования `ViewService`.
9. При команде из чата `CommandService` экспортирует сцену, отправляет ее в Python API и выполняет полученные команды над объектами.
10. `ObjectManager` записывает изменения в историю, чтобы работали Undo/Redo.
11. При сохранении `DxfService` или `DxfIO` записывает результат в DXF R12.

## Технологии и зависимости

- C# / .NET Framework 4.7.2.
- Windows Forms.
- CADability для геометрических объектов.
- Microsoft WebView2 для встроенного HTML/JS-чата.
- Python FastAPI для локального AI-бэкенда.
- Ollama API для преобразования пользовательской фразы в JSON-команды.
- PyInstaller для упаковки Python-бэкенда в `.exe`.

## Структура проекта

```text
.
├── WindowsFormsApp1.slnx
├── build_backend.ps1
├── build_release.ps1
├── packages/
└── WindowsFormsApp1/
    ├── WindowsFormsApp1.csproj
    ├── Program.cs
    ├── MainForm.cs
    ├── DxfIO.cs
    ├── CadLinkedObject.cs
    ├── CadObjectService.cs
    ├── GeometryHelper.cs
    ├── FormViewer.cs
    ├── PanelControl.cs
    ├── PlanPolyline.cs
    ├── PlacedObject.cs
    ├── Plugin.cs
    ├── Models/
    ├── Services/
    ├── Properties/
    └── apps/
        ├── aichat/
        └── OllamaFormatter/
```

Служебные каталоги `bin`, `obj`, `.vs`, `.tmp`, `packages`, `.venv`, `dist`, `build`, `__pycache__` содержат сборочные артефакты, NuGet-пакеты, кеши IDE, виртуальные окружения и готовые бинарники. Их обычно не редактируют вручную при работе с логикой приложения.

## Файлы в корне репозитория

### `WindowsFormsApp1.slnx`

Файл решения Visual Studio нового формата. Используется для открытия проекта в Visual Studio.

### `build_backend.ps1`

PowerShell-скрипт сборки Python-бэкенда `OllamaFormatter`.

Что делает:

- находит или выбирает Python;
- создает `.venv`, если его нет;
- ставит зависимости из `requirements.txt`;
- ставит `pyinstaller`;
- собирает `run_backend.py` в папку `dist`;
- поддерживает ключ `-Clean`, который удаляет старые `build` и `dist`.

### `build_release.ps1`

Скрипт полной release-сборки.

Что делает:

- находит `MSBuild.exe`;
- сначала запускает `build_backend.ps1`;
- затем собирает `WindowsFormsApp1.csproj` в конфигурации `Release`;
- выводит путь к release-папке.

### `packages/`

Папка NuGet-пакетов. Здесь лежат зависимости проекта: CADability, WebView2, MathNet, AutoCAD.NET и системные библиотеки. Это внешние пакеты, не исходный код приложения.

## Основные C# файлы

### `WindowsFormsApp1/WindowsFormsApp1.csproj`

MSBuild-проект приложения.

Главное:

- `OutputType` равен `WinExe`, значит собирается Windows-приложение;
- целевая платформа: `.NET Framework 4.7.2`;
- подключены `CADability`, `Microsoft.Web.WebView2`, `System.Drawing.Common` и другие зависимости;
- включен символ компиляции `USE_WEBVIEW2`;
- после сборки цель `CopyIntegratedApps` копирует `apps/aichat/dist` и собранный `apps/OllamaFormatter/dist/OllamaFormatter` в выходную папку.

### `WindowsFormsApp1/Program.cs`

Входная точка C# приложения.

Класс:

- `Program` - статический класс запуска.

Главный метод:

- `Main()` читает `.env` из папки запуска, кладет пары `KEY=VALUE` в переменные окружения, включает визуальные стили WinForms и запускает `MainForm`.

### `WindowsFormsApp1/MainForm.cs`

Главная форма приложения. Это центральный файл UI и координации сервисов.

Что делает:

- создает меню `Файл`, команды открытия и сохранения DXF;
- создает кнопки Undo/Redo и список истории;
- создает панель чертежа;
- создает правую панель с WebView2;
- запускает `IntegratedAppHost`, `WebSocketServer`, `ObjectManager`, `CommandService`, `RenderService`, `ViewService`, `DxfService`;
- загружает DXF, преобразует полилинии и окружности в CADability-объекты;
- обрабатывает выбор объектов мышью;
- поддерживает масштабирование колесом мыши и панорамирование;
- сохраняет текущую сцену обратно в DXF.

Класс:

- `MainForm : Form` - основное окно редактора.

Важные методы:

- `InitializeForm()` - создает WinForms-интерфейс.
- `InitializeServices()` - создает и связывает сервисы.
- `LoadDXFFile()` - читает DXF и строит внутренние объекты.
- `SaveDXFFile()` - сохраняет сцену.
- `DrawingPanel_Paint()` - перерисовка чертежа.
- `DrawingPanel_MouseClick()` - выбор объекта.
- `DrawingPanel_MouseWheel()` - зум.
- `DrawingPanel_MouseDown/Move/Up()` - панорамирование.
- `MoveSelected()`, `RotateSelected()`, `DeleteSelected()`, `SwapWithSecond()` - команды редактирования.

### `WindowsFormsApp1/DxfIO.cs`

Статический модуль чтения и записи DXF. Работает с простыми сущностями DXF: `LWPOLYLINE`, `POLYLINE`, `LINE`, `ARC`, `CIRCLE`, `TEXT`, `MTEXT`.

Классы:

- `DxfText` - данные текстовой DXF-сущности: текст, координаты, высота, поворот, цвет.
- `DxfCircle` - данные окружности: центр, радиус, цвет.
- `DxfReadResult` - результат чтения DXF: списки полилиний, текстов и окружностей.
- `DxfIO` - статический класс с парсингом и экспортом.

Важные методы `DxfIO`:

- `ReadAllData()` - читает все поддерживаемые сущности.
- `ReadClosedPolylines()` - возвращает только закрытые полилинии.
- `ReadAllPolylines()` - возвращает все полилинии.
- `ParseArc()` - аппроксимирует дугу набором вершин.
- `ParseCircle()` - читает окружность.
- `ParseText()` - читает `TEXT` и `MTEXT`.
- `ParseLwPolyline()` - читает `LWPOLYLINE`.
- `ParsePolylineR12()` - читает старый R12 `POLYLINE` с `VERTEX`.
- `ParseLine()` - превращает отрезок в полилинию из двух точек.
- `Export()` - пишет DXF R12.
- `WritePolylineR12()`, `WriteCircleR12()`, `WriteTextR12()` - низкоуровневая запись сущностей.

### `WindowsFormsApp1/PlanPolyline.cs`

Простая внутренняя модель полилинии без зависимости от CADability.

Классы и структуры:

- `PlanPolyline` - список 2D-вершин и флаг замкнутости.
- `Point2D` - структура точки с координатами `x` и `y`.

Методы:

- `AddVertex()` - добавить вершину.
- `GetPointAt()` - получить вершину по индексу.
- `GetVertices()` - получить копию списка вершин.
- `Clear()` - очистить полилинию.

### `WindowsFormsApp1/PlacedObject.cs`

Модели для размещаемых объектов старого сценария экспорта.

Классы:

- `PlacedObject` - объект с позицией, поворотом и описанием формы.
- `ObjectInfo` - описание формы: номер, тип, ширина, высота, радиус.

Используется в `DxfIO.Export()` для записи прямоугольников и окружностей с текстовыми номерами.

### `WindowsFormsApp1/CadLinkedObject.cs`

Главная модель связанного CAD-объекта.

Класс:

- `CadLinkedObject` - объединяет геометрию, внешний контур и текстовую подпись.

Свойства:

- `Id` - внутренний уникальный идентификатор объекта.
- `Boundary` - основной контур объекта.
- `Label` - текст внутри контура, если найден.
- `Geometry` - список дополнительных геометрических объектов.
- `HasLabel` - есть ли связанная подпись.
- `DisplayName` - человекочитаемое имя, например `Group [12]`.

Методы:

- `Move()` - переносит контур, дополнительную геометрию и текст.
- `Rotate()` - поворачивает объект вокруг точки.
- `GetExtent()` - считает ограничивающий прямоугольник.
- `GetCenter()` - возвращает центр по габаритам.
- `ContainsTextPoint()` - проверяет, лежит ли подпись внутри контура.

### `WindowsFormsApp1/CadObjectService.cs`

Сервис работы со связанными объектами для CADability-представления. Часть функций похожа на `ObjectManager`, но этот класс больше похож на отдельный слой выбора и операций над объектами.

Классы:

- `CadObjectService` - хранит список `CadLinkedObject`, текущий выбор и умеет выполнять базовые операции.
- `SelectedInfo` - структура с информацией о выбранном объекте.

Возможности:

- сформировать объекты из полилиний и текстов;
- выбрать объект по точке;
- сбросить выбор;
- переместить, повернуть, удалить выбранный объект;
- поменять выбранный объект со вторым объектом;
- вернуть все тексты и полилинии;
- уведомлять UI через события `SelectionChanged` и `Log`.

### `WindowsFormsApp1/GeometryHelper.cs`

Статический набор геометрических функций. Используется там, где не нужен полноценный сервис.

Класс:

- `GeometryHelper` - внутренний статический помощник.

Методы:

- `IsNumericText()` - проверяет, является ли строка числом.
- `IsPointInsidePolyline()` - проверяет точку внутри полигона.
- `DistancePointToSegment()` - расстояние от точки до отрезка.
- `DistanceToPolyline()` - минимальное расстояние от точки до полилинии.

### `WindowsFormsApp1/FormViewer.cs`

Альтернативная или старая форма редактора DXF. Она самостоятельно создает интерфейс с канвой, списком объектов и кнопками управления.

Класс:

- `FormViewer : Form` - отдельный просмотрщик/редактор.

Что умеет:

- загружать DXF;
- сохранять DXF;
- создавать прямоугольник;
- удалять выбранный объект;
- двигать и поворачивать выбранный объект;
- выбирать объект на канве;
- рисовать геометрию;
- масштабировать и панорамировать вид.

В текущем основном запуске используется `MainForm`, а `FormViewer` остается как дополнительная форма или предыдущая версия интерфейса.

### `WindowsFormsApp1/PanelControl.cs`

Простой тестовый `UserControl`.

Класс:

- `PanelControl : UserControl` - белая панель с текстом `ПАНЕЛЬ РАБОТАЕТ`.

Вероятно используется как проверочный компонент или заглушка.

### `WindowsFormsApp1/Plugin.cs`

Минимальная точка жизненного цикла плагина.

Класс:

- `Plugin` - статический класс с методами инициализации и завершения.

Методы:

- `Initialize()` - пишет в консоль, что плагин инициализирован.
- `Terminate()` - пишет в консоль, что плагин завершен.

### `WindowsFormsApp1/App.config`

Конфигурационный файл .NET приложения. Используется рантаймом .NET Framework для настроек приложения и binding redirects, если они нужны.

### `WindowsFormsApp1/packages.config`

Список NuGet-зависимостей старого формата `packages.config`.

### `WindowsFormsApp1/WindowsFormsApp1.sln`

Файл решения Visual Studio внутри папки проекта.

## C# модели

### `WindowsFormsApp1/Models/CircleData.cs`

Класс:

- `CircleData` - связывает исходную окружность DXF и ее визуальное представление в виде CADability `Polyline`.

Свойства:

- `Original` - исходная модель `DxfCircle`.
- `Visual` - полилиния, аппроксимирующая окружность.

Методы:

- `UpdateVisual()` - пересоздает полилинию по центру и радиусу из `Original`.
- `UpdateFromVisual()` - обновляет центр исходной окружности по текущим вершинам `Visual`.

## C# сервисы

### `WindowsFormsApp1/Services/GeometryService.cs`

Сервис геометрических операций и конвертации моделей.

Класс:

- `GeometryService` - нестатический аналог `GeometryHelper` с дополнительными методами.

Методы:

- `IsNumericText()` - проверяет числовые подписи.
- `IsPointInsidePolyline()` - определяет попадание точки внутрь контура.
- `GetPolylineArea()` - считает площадь полилинии.
- `DistanceToPolyline()` - расстояние от точки до полилинии.
- `GetObjectCenter()` - центр объекта.
- `ConvertCircleToPolyline()` - превращает окружность DXF в полилинию из 64 сегментов.
- `ConvertToCadabilityPolyline()` - превращает `PlanPolyline` в CADability `Polyline`.
- `ConvertFromCadabilityPolyline()` - обратное преобразование.

### `WindowsFormsApp1/Services/ObjectManager.cs`

Главный сервис состояния объектов и истории изменений.

Класс:

- `ObjectManager` - хранит текущие объекты, окружности и историю Undo/Redo.

Публичные свойства:

- `Objects` - список связанных объектов.
- `Circles` - список окружностей.
- `History` - список записей истории.
- `HistoryIndex` - текущая позиция в истории.
- `CanUndo`, `CanRedo` - доступность отката и повтора.

События:

- `ObjectsChanged` - объекты изменились, UI должен перерисоваться.
- `HistoryChanged` - история изменилась, UI должен обновить кнопки и список.

Методы:

- `Clear()` - очистить сцену.
- `AddPolyline()` - добавить полилинию как объект.
- `AddCircle()` - добавить окружность как объект.
- `BuildLinkedObjects()` - создать объекты и связать числовые тексты с контурами.
- `RemoveObject()` - удалить объект.
- `MoveObject()` - переместить объект.
- `RotateObject()` - повернуть объект.
- `SwapObjects()` - поменять два объекта местами.
- `Undo()` - откатить последнее действие.
- `Redo()` - повторить отмененное действие.
- `ClearHistory()` - очистить историю.

Внутренние классы истории:

- `HistoryEntry` - базовый абстрактный класс записи истории.
- `MoveHistoryEntry` - откат/повтор перемещения.
- `RotateHistoryEntry` - откат/повтор поворота.
- `SwapHistoryEntry` - откат/повтор обмена местами.
- `DeleteHistoryEntry` - откат/повтор удаления.

### `WindowsFormsApp1/Services/DxfSefvice.cs`

Сервис экспорта DXF. В имени файла есть опечатка: `DxfSefvice.cs`, но класс называется `DxfService`.

Класс:

- `DxfService` - записывает DXF R12.

Методы:

- `WritePolylineR12()` - запись полилинии.
- `WriteCircleR12()` - запись окружности.
- `WriteTextR12()` - запись текста.
- `ExportWithCirclesAndText()` - экспорт списков полилиний, окружностей и текстов в один DXF-файл.

### `WindowsFormsApp1/Services/ViewService.cs`

Сервис координат вида.

Класс:

- `ViewService` - хранит масштаб и смещение канвы.

Свойства:

- `Scale` - текущий масштаб.
- `OffsetX`, `OffsetY` - смещение экрана.

Методы:

- `WorldToScreen()` - переводит мировые координаты в экранные.
- `ScreenToWorld()` - переводит экранные координаты в мировые.
- `FitToView()` - рассчитывает масштаб и смещение, чтобы объекты поместились в панели.
- `Zoom()` - масштабирование вокруг точки мыши.
- `Pan()` - сдвиг вида.

### `WindowsFormsApp1/Services/RenderService.cs`

Сервис рисования сцены на `Graphics`.

Класс:

- `RenderService` - рисует объекты, контуры и подписи.

Методы:

- `Render()` - основной метод отрисовки списка объектов.
- `DrawPolyline()` - рисует сегменты полилинии.
- `DrawText()` - рисует подпись объекта с контуром/тенью для читаемости.

### `WindowsFormsApp1/Services/CommandService.cs`

Сервис команд и связи с AI-бэкендом.

DTO-классы:

- `SceneObjectDto` - объект сцены для отправки в Python: `handle`, `number`, `shape`, `x`, `y`.
- `SceneDto` - список объектов сцены.
- `PlanRequest` - запрос к бэкенду: пользовательский `prompt` и `scene`.
- `BackendCommand` - команда, которую вернул бэкенд: `move`, `rotate`, `delete`, `swap`, `clear_selection`.
- `PlanResponse` - список команд.

Основной класс:

- `CommandService` - экспортирует сцену, отправляет запрос в Python API и выполняет команды.

Важные свойства-колбэки:

- `OnLog` - вывод логов в UI.
- `RequestRefresh` - просьба перерисовать интерфейс.
- `GetObjects` - функция получения текущих объектов.

Методы:

- `ExportSceneJson()` - собирает JSON текущей сцены.
- `SendPromptAndExecuteAsync()` - отправляет текст команды и сцену на `/plan`, получает команды и выполняет их.
- `ExecuteCommandAsync()` - применяет одну команду к объектам через `ObjectManager`.
- `BuildJson()` - вручную строит JSON-запрос.
- `ParseBackendResponse()` - вручную извлекает команды из JSON-ответа.

### `WindowsFormsApp1/Services/WebSocketServer.cs`

Минимальный WebSocket-сервер без `HttpListener`, реализованный поверх `TcpListener`.

Класс:

- `WebSocketServer` - принимает сообщения от фронтенда и отправляет ответы обратно.

Что делает:

- читает адрес из `WS_BIND_ADDRESS`, по умолчанию порт `8081`;
- выполняет WebSocket handshake;
- читает текстовые фреймы;
- обрабатывает сообщения типа `user_message`;
- передает текст в `CommandService.SendPromptAndExecuteAsync()`;
- возвращает фронтенду статус и список выполненных команд.

Методы:

- `Start()` - запустить сервер.
- `Stop()` - остановить сервер и закрыть клиентов.
- `AcceptLoopAsync()` - принимать клиентов.
- `HandleClientAsync()` - обработать одного клиента.
- `ReadMessageAsync()` - разобрать WebSocket-фрейм.
- `SendJsonToClientAsync()` - отправить JSON.
- `SimpleJson()` - простая сериализация словаря.

### `WindowsFormsApp1/Services/IntegratedAppHost.cs`

Сервис запуска встроенных приложений и настройки окружения.

Класс:

- `IntegratedAppHost : IDisposable` - управляет Python-бэкендом и путями фронтенда.

Константы:

- `FrontendVirtualHost` - виртуальный host для WebView2.
- `WebSocketUrl` - URL WebSocket-сервера.
- `BackendUrl` - URL Python API.

Методы:

- `ConfigureEnvironment()` - выставляет `VITE_FRONTEND_URL`, `VITE_WS_ADRESS`, `WS_BIND_ADDRESS`, `BACKEND_URL`, если они еще не заданы.
- `Start()` - ищет папку `apps`, запускает formatter и проверяет frontend build.
- `Stop()` - завершает запущенные процессы.
- `IsFrontendRunning()` - проверяет наличие `index.html`.
- `GetFrontendUrl()` - возвращает URL для WebView2.
- `GetFrontendDistPath()` - путь к `apps/aichat/dist`.
- `GetFrontendIndexPath()` - путь к `index.html`.
- `StartFormatter()` - запускает `OllamaFormatter.exe`, `dist/OllamaFormatter.exe` или `python -m uvicorn main:app`.
- `FindAppsRoot()` - ищет папку `apps` в нескольких возможных местах.

## Properties

### `WindowsFormsApp1/Properties/AssemblyInfo.cs`

Метаданные сборки: название, версия, GUID и другие атрибуты .NET assembly.

### `WindowsFormsApp1/Properties/Resources.resx`

Файл ресурсов WinForms. Может хранить строки, изображения и другие ресурсы.

### `WindowsFormsApp1/Properties/Resources.Designer.cs`

Автосгенерированный C# доступ к ресурсам из `Resources.resx`. Обычно не редактируется вручную.

### `WindowsFormsApp1/Properties/Settings.settings`

Настройки приложения Visual Studio.

### `WindowsFormsApp1/Properties/Settings.Designer.cs`

Автосгенерированный доступ к настройкам. Обычно не редактируется вручную.

## Встроенный фронтенд

### `WindowsFormsApp1/apps/aichat/dist/index.html`

Собранный HTML-файл чата. Его открывает WebView2 внутри `MainForm`.

### `WindowsFormsApp1/apps/aichat/dist/assets/*.js`

Собранный JavaScript фронтенда. Отвечает за интерфейс чата и WebSocket-связь с C# приложением.

### `WindowsFormsApp1/apps/aichat/dist/assets/*.css`

Собранные стили фронтенда.

### `WindowsFormsApp1/apps/aichat/dist/vite.svg`

Статический asset Vite. Не влияет на C# логику.

Каталог `dist` является результатом сборки фронтенда. Исходников фронтенда в текущем дереве не видно, поэтому редактировать интерфейс чата по-настоящему нужно в исходном frontend-проекте, если он есть отдельно.

## Python-бэкенд OllamaFormatter

Папка: `WindowsFormsApp1/apps/OllamaFormatter`.

Назначение: принять сцену и пользовательскую команду от C# приложения, попросить Ollama вернуть строгий JSON-план, затем преобразовать этот план в команды с реальными `handle` объектов.

### `WindowsFormsApp1/apps/OllamaFormatter/main.py`

FastAPI-приложение.

Класс:

- `PlanRequest` - Pydantic-модель запроса: `prompt` и `scene`.

Эндпоинты:

- `GET /health` - проверка работоспособности, возвращает `{"status":"ok"}`.
- `POST /plan` - принимает команду и сцену, вызывает LLM и resolver, возвращает `{"commands":[...]}`.

### `WindowsFormsApp1/apps/OllamaFormatter/planner.py`

Модуль общения с Ollama.

Константы:

- `OLLAMA_URL` - адрес Ollama API.
- `MODEL` - модель Ollama, сейчас `qwen2.5:7b`.

Функции:

- `build_prompt(scene, user_prompt)` - собирает большой инструктивный prompt для LLM.
- `ask_llm(scene, user_prompt)` - отправляет запрос в Ollama `/api/generate`, требует ответ в формате `PLANNER_SCHEMA`, парсит JSON.

Важный смысл: LLM работает не напрямую с внутренними `handle`, а с номерами объектов из `scene.objects[].number`.

### `WindowsFormsApp1/apps/OllamaFormatter/schemas.py`

JSON Schema для ответа LLM.

Содержит:

- `PLANNER_SCHEMA` - схема объекта с массивом `commands`.

Допустимые действия:

- `move`
- `rotate`
- `delete`
- `swap`
- `clear_selection`

Поля команды:

- `object_number`
- `target_object_number`
- `direction`
- `distance`
- `angle_deg`

### `WindowsFormsApp1/apps/OllamaFormatter/resolver.py`

Модуль преобразования LLM-плана в исполнимые команды C#.

Функции:

- `build_handle_map(scene)` - строит словарь `номер объекта -> handle`.
- `direction_to_delta(direction, distance)` - превращает направление `up/down/left/right` в `dx/dy`.
- `resolve_commands(scene, llm_plan)` - фильтрует невалидные команды, заменяет номера объектов на `handle`, возвращает C#-совместимый формат.

Пример преобразования:

- LLM: `{"action":"move","object_number":"5","direction":"right","distance":100}`
- C# получает: `{"action":"move","handle":"...","dx":100,"dy":0}`

### `WindowsFormsApp1/apps/OllamaFormatter/run_backend.py`

Точка запуска Python API через Uvicorn.

Запускает:

```text
127.0.0.1:8000
```

Используется и для локального запуска, и как входной файл для PyInstaller.

### `WindowsFormsApp1/apps/OllamaFormatter/requirements.txt`

Python-зависимости бэкенда. По коду используются FastAPI, Uvicorn, Pydantic, Requests.

### `WindowsFormsApp1/apps/OllamaFormatter/README.md`

Отдельный README именно для Python-бэкенда.

### `WindowsFormsApp1/apps/OllamaFormatter/sample_scene.json`

Пример JSON-сцены для ручной проверки бэкенда.

### `WindowsFormsApp1/apps/OllamaFormatter/OllamaFormatter.spec`

Файл спецификации PyInstaller. Используется при сборке `.exe`.

### `WindowsFormsApp1/apps/OllamaFormatter/app/main.py`

Дополнительный или старый вариант расположения FastAPI-приложения внутри подпакета `app`. Основная текущая сборка через `run_backend.py` импортирует `main` из корня `OllamaFormatter`.

### `WindowsFormsApp1/apps/OllamaFormatter/app/__init__.py`

Маркер Python-пакета `app`.

### `WindowsFormsApp1/apps/OllamaFormatter/build/`

Временные файлы PyInstaller. Это артефакты сборки, не исходный код.

### `WindowsFormsApp1/apps/OllamaFormatter/dist/`

Готовый собранный Python-бэкенд. Содержит `OllamaFormatter.exe` и внутренние библиотеки. Эти файлы копируются в release-сборку C# проекта.

### `WindowsFormsApp1/apps/OllamaFormatter/.venv/`

Локальное Python-окружение. Не редактируется вручную.

### `WindowsFormsApp1/apps/OllamaFormatter/__pycache__/`

Кеш Python-байткода. Не редактируется.

## Список всех классов и что они делают

### UI и запуск

- `Program` - стартует приложение и загружает переменные из `.env`.
- `MainForm` - главное окно редактора DXF и координатор сервисов.
- `FormViewer` - альтернативный/старый самостоятельный просмотрщик DXF.
- `PanelControl` - тестовая WinForms-панель.
- `Plugin` - минимальные методы жизненного цикла плагина.

### Геометрические модели

- `PlanPolyline` - простая 2D-полилиния.
- `Point2D` - точка `x/y`.
- `PlacedObject` - размещенный объект с позицией, поворотом и описанием.
- `ObjectInfo` - параметры формы размещенного объекта.
- `DxfText` - текстовая сущность DXF.
- `DxfCircle` - окружность DXF.
- `DxfReadResult` - контейнер результата чтения DXF.
- `CircleData` - связь исходной окружности DXF и визуальной полилинии.
- `CadLinkedObject` - главный рабочий объект сцены: контур, подпись, геометрия, ID.

### Сервисы C#

- `DxfIO` - статический парсер и экспортер DXF.
- `DxfService` - сервис записи DXF R12.
- `GeometryHelper` - статические геометрические функции.
- `GeometryService` - сервис геометрии и конвертации.
- `ObjectManager` - хранит объекты, окружности и историю изменений.
- `HistoryEntry` - базовая запись истории внутри `ObjectManager`.
- `MoveHistoryEntry` - история перемещения.
- `RotateHistoryEntry` - история поворота.
- `SwapHistoryEntry` - история обмена объектами.
- `DeleteHistoryEntry` - история удаления.
- `RenderService` - отрисовка сцены.
- `ViewService` - масштаб, смещение, преобразование координат.
- `CommandService` - связь C# с AI-бэкендом и выполнение команд.
- `WebSocketServer` - локальный WebSocket для фронтенда чата.
- `IntegratedAppHost` - запуск Python-бэкенда и поиск фронтенда.
- `CadObjectService` - сервис выбора и операций над `CadLinkedObject`.

### DTO C#

- `SceneObjectDto` - объект сцены для отправки в Python.
- `SceneDto` - список объектов сцены.
- `PlanRequest` - запрос к AI-бэкенду.
- `BackendCommand` - команда от AI-бэкенда для C#.
- `PlanResponse` - контейнер списка команд.
- `SelectedInfo` - информация о выбранном объекте.

### Python

- `PlanRequest` в `apps/OllamaFormatter/main.py` - Pydantic-модель входного запроса API.

В Python остальная логика организована функциями, а не классами:

- `build_prompt()` - собирает prompt.
- `ask_llm()` - вызывает Ollama.
- `build_handle_map()` - связывает номер объекта с handle.
- `direction_to_delta()` - переводит направление в смещение.
- `resolve_commands()` - делает команды исполнимыми для C#.

## Переменные окружения

Приложение может читать `.env` при запуске. Также `IntegratedAppHost` выставляет значения по умолчанию, если переменные не заданы.

Важные переменные:

- `BACKEND_URL` - адрес Python API. По умолчанию в `IntegratedAppHost`: `http://127.0.0.1:8000`. В `CommandService` запасной адрес сейчас другой: `http://172.20.10.5:8000`.
- `WS_BIND_ADDRESS` - адрес для WebSocket-сервера. По умолчанию `http://localhost:8081`.
- `VITE_WS_ADRESS` - адрес WebSocket для фронтенда. В имени есть опечатка `ADRESS`, но код использует именно это имя.
- `VITE_FRONTEND_URL` - URL фронтенда для WebView2.

## Сборка

### Сборка Python-бэкенда

```powershell
.\build_backend.ps1
```

С очисткой старых артефактов:

```powershell
.\build_backend.ps1 -Clean
```

### Release-сборка всего приложения

```powershell
.\build_release.ps1
```

Скрипт сначала собирает Python-бэкенд, затем C# проект.

## Локальный запуск Python API

Из папки `WindowsFormsApp1/apps/OllamaFormatter`:

```powershell
python -m uvicorn main:app --host 127.0.0.1 --port 8000
```

Или:

```powershell
python run_backend.py
```

Проверка:

```text
GET http://127.0.0.1:8000/health
```

## Что важно знать при доработке

- `MainForm` сейчас является главным рабочим UI.
- `ObjectManager` отвечает за состояние и историю. Новые операции над объектами лучше добавлять через него, чтобы работал Undo/Redo.
- `CommandService` является мостом между UI, объектами и Python AI API.
- `resolver.py` специально отделен от `planner.py`: LLM выбирает объекты по видимым номерам, а resolver заменяет их на внутренние `handle`.
- `DxfSefvice.cs` содержит опечатку в имени файла, но класс `DxfService` рабочий.
- В нескольких местах есть ручная JSON-сборка/разбор. Это работает для текущего простого формата, но при расширении команд лучше заменить на нормальную JSON-библиотеку.
- Некоторые русские строки в исходниках выглядят как поврежденная кодировка. Логика от этого не обязательно ломается, но пользовательские сообщения могут отображаться некорректно.

