# Инструкция по запуску проекта

Проект состоит из Windows Forms приложения на .NET Framework 4.7.2, встроенного WebView2-фронтенда `apps/aichat` и Python-сервиса `apps/OllamaFormatter` для работы с Ollama.

## Требования

- Windows.
- Visual Studio или Visual Studio Build Tools с поддержкой .NET Framework 4.7.2.
- .NET Framework 4.7.2 Developer Pack, если проект не собирается из Visual Studio.
- Microsoft Edge WebView2 Runtime.
- Node.js и npm для сборки фронтенда.
- Python 3.11+ для запуска или сборки Python-бэкенда.
- Запущенная Ollama и установленная модель, которую использует `OllamaFormatter` (`qwen2.5:7b`, если настройки не менялись).

## Быстрый запуск из Visual Studio

1. Откройте решение:

```powershell
WindowsFormsApp1\WindowsFormsApp1.sln
```

или файл решения нового формата:

```powershell
WindowsFormsApp1.slnx
```

2. Соберите фронтенд:

```powershell
cd WindowsFormsApp1\apps\aichat
npm install
npm run build
```

После сборки должна появиться папка:

```text
WindowsFormsApp1\apps\aichat\dist
```

3. Подготовьте Python-бэкенд:

```powershell
cd ..\OllamaFormatter
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
```

4. Вернитесь в Visual Studio, выберите конфигурацию `Debug` и запустите проект `WindowsFormsApp1`.

При старте приложение само попытается поднять Python API на `http://127.0.0.1:8000` и открыть встроенный чат через WebView2.

## Запуск через готовую Release-сборку

Перед Release-сборкой соберите фронтенд:

```powershell
cd WindowsFormsApp1\apps\aichat
npm install
npm run build
cd ..\..\..
```

Затем из корня репозитория выполните:

```powershell
.\build_release.ps1
```

Скрипт:

- собирает Python-бэкенд через `build_backend.ps1`;
- собирает C# проект в конфигурации `Release`;
- копирует уже собранные встроенные приложения в выходную папку.

Готовый exe будет находиться здесь:

```text
WindowsFormsApp1\bin\Release\WindowsFormsApp1.exe
```

## Отдельная сборка Python-бэкенда

Если нужно пересобрать только `OllamaFormatter`, выполните из корня проекта:

```powershell
.\build_backend.ps1
```

С очисткой старых артефактов:

```powershell
.\build_backend.ps1 -Clean
```

После успешной сборки исполняемый файл появится в:

```text
WindowsFormsApp1\apps\OllamaFormatter\dist\OllamaFormatter\OllamaFormatter.exe
```

## Локальный запуск Python API вручную

Если нужно запустить API отдельно от WinForms-приложения:

```powershell
cd WindowsFormsApp1\apps\OllamaFormatter
.\.venv\Scripts\python.exe -m uvicorn main:app --host 127.0.0.1 --port 8000
```

Проверка:

```text
http://127.0.0.1:8000/health
```

## Переменные окружения

Приложение читает `.env` из папки запуска. Если переменные не заданы, часть значений выставляется автоматически.

Основные переменные:

- `BACKEND_URL` - адрес Python API, обычно `http://127.0.0.1:8000`.
- `WS_BIND_ADDRESS` - адрес WebSocket-сервера, обычно `http://localhost:8081`.
- `VITE_WS_ADRESS` - адрес WebSocket для фронтенда. В имени переменной намеренно используется `ADRESS`, так ожидает текущий код.
- `VITE_FRONTEND_URL` - URL фронтенда для WebView2.
- `OLLAMA_FORMATTER_USE_DIST=1` - заставляет приложение предпочитать собранный `OllamaFormatter.exe` вместо запуска Python-кода из исходников.

## Частые проблемы

Если в правой панели не открывается чат, проверьте, что выполнена команда:

```powershell
cd WindowsFormsApp1\apps\aichat
npm run build
```

Если AI-команды не работают, проверьте:

- доступен ли Python API на `http://127.0.0.1:8000/health`;
- запущена ли Ollama;
- доступна ли нужная модель Ollama;
- не занят ли порт `8000` другим процессом.

Если проект не собирается из-за NuGet-пакетов, восстановите пакеты в Visual Studio или убедитесь, что папка `packages` находится в корне проекта.
