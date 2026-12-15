# AgentSimulator

Приложение на Unity для моделирования навигации автономного агента в двумерной сцене с препятствиями и оценки обученных нейросетевых политик (PPO и SAC) через ML-Agents.

## Основные возможности

- Три пресета арены 10×10 м: пустая карта (`Empty`), статические препятствия (`StaticObstacles`) и движущиеся препятствия (`DynamicObstacles`).
- Переключение обученных моделей формата `.onnx` и ручного управления (`WASD` / стрелки) в реальном времени без перезапуска сцены.
- Поддержка дискретного (4 действия) и непрерывного (линейная и угловая скорость) пространства действий.
- Визуализация 13 лучей `RayPerceptionSensorComponent3D` (сектор обзора 240°, дальность 6 м) и траектории движения (`TrailRenderer`), управление скоростью симуляции (`0.5x–5x`) и камерой (правая кнопка мыши).
- Телеметрия текущего эпизода и прогона: номер эпизода и шага, доля успешных попыток (`Success Rate`), средняя награда, среднее число столкновений и эффективность пути (`Path Efficiency`).
- Автоматический бенчмарк на 100 эпизодов с выводом графика наград внутри приложения и сохранением подробного CSV-отчета в `Application.persistentDataPath/Benchmarks/`.
- Отдельная сцена `TrainingScene.unity` с 16 параллельными аренами для обучения без отрисовки графики (`headless`).

## Структура проекта

- `Assets/Scripts/AgentCore/AutonomousAgent.cs` — сбор наблюдений, награды, логика столкновений и ручное управление.
- `Assets/Scripts/Environment/ArenaController.cs` — генерация стартовых позиций агента и цели, переключение пресетов препятствий.
- `Assets/Scripts/Environment/DynamicObstacle.cs` — движение патрулирующих препятствий в `FixedUpdate`.
- `Assets/Scripts/Simulation/ModelSwitcher.cs` — загрузка `.onnx`-моделей и переключение параметров поведения.
- `Assets/Scripts/Simulation/TrainingEnvBootstrap.cs` — настройка частоты шагов и таймскейла в среде обучения.
- `Assets/Scripts/Telemetry/MetricsCollector.cs` — подсчет метрик эпизодов и скользящих средних.
- `Assets/Scripts/Telemetry/BenchmarkRunner.cs` — запуск серии из 100 эпизодов и экспорт CSV.
- `Assets/Scripts/UI/SimulatorHUD.cs` — интерфейс управления симуляцией и панель телеметрии.
- `Assets/Scripts/UI/BenchmarkChartWindow.cs` — окно с графиком наград по 100 эпизодам и сводкой метрик.
- `Assets/Scripts/UI/CameraOrbitController.cs` — вращение камеры вокруг арены.
- `Assets/AI Models/` — обученные политики `.onnx` (`PPO_Disc_Static`, `PPO_Cont_Static`, `PPO_Disc_Dynamic`, `PPO_Cont_Dynamic`, `SAC_Cont_Static`, `SAC_Cont_Dynamic`).
- `Assets/Scenes/AppMainScene.unity` — основная сцена приложения с интерфейсом.
- `Assets/Scenes/TrainingScene.unity` — сцена с 16 аренами для обучения агентов.
- `Assets/Prefabs/TrainingArea.prefab` — префаб одной тренировочной арены.
- `ml-agents/config/` — YAML-конфигурации для `PPO`, `SAC` и curriculum learning.
- `scripts/` — PowerShell-скрипты запуска обучения (`train_v2.ps1`, `train_v3_curriculum.ps1`) и Python-скрипт построения графиков (`plot_results.py`).
- `report/` — исходники отчета по практике в LaTeX (`TESIS2026.tex`, главы и иллюстрации) и собранные PDF.

## Запуск приложения

Готовая сборка (`AgentSimulator.exe`) открывается напрямую без установки Unity Editor. В левой панели выбирается пресет карты, модель или ручной режим, затем симуляция запускается кнопкой `Start` либо серией из 100 эпизодов через `Run Benchmark (100 ep)`. После завершения бенчмарка графики открываются по кнопке `View Charts`, а исходный CSV-файл сохраняется в `Application.persistentDataPath/Benchmarks/`.

При открытии исходников в Unity (версия 6000.3.6f1, пакет `com.unity.ml-agents` 2.0.2) достаточно открыть сцену `Assets/Scenes/AppMainScene.unity` и нажать `Play`.

## Обучение моделей

Для обучения используется предварительно собранная headless-сборка сцены `Assets/Scenes/TrainingScene.unity` (`Builds/TrainEnv/TrainEnv.exe`) и среда Python с пакетом `mlagents`.

Базовые запуски с нуля описаны в `scripts/train_v2.ps1`, дообучение с переносом весов (`Curriculum Learning`, например перенос `PPO_Cont_Static` на динамическую карту) — в `scripts/train_v3_curriculum.ps1`. Пример ручного запуска обучения PPO на статической карте:

```powershell
mlagents-learn ml-agents/config/PPO_Config.yaml --env=Builds/TrainEnv/TrainEnv.exe --run-id=PPO_Cont_Static --no-graphics --time-scale=20
```

После обучения итоговые `.onnx`-файлы копируются в `Assets/AI Models/`, а графики сходимости и сравнения метрик строятся скриптом `scripts/plot_results.py`.

## Стек

Unity 6000.3.6f1 (C#), Unity ML-Agents Toolkit 4.0.0, PyTorch, Python (`pandas`, `matplotlib`, `tensorboard`), LaTeX (MiKTeX / XeLaTeX / pdfLaTeX).
