<p align="center">
  <img src="assets/logo.png" width="96" height="96" alt="CursorFlow logo" />
</p>

<h1 align="center">CursorFlow</h1>

<p align="center">
  <strong>Ultra-lightweight native Windows cursor with smooth pendulum physics (~0.2% CPU, ~20 MB RAM).</strong><br/>
  <strong>Сверхлёгкий нативный курсор для Windows с плавной физикой маятника (~0.2% CPU, ~20 МБ RAM).</strong>
</p>

<p align="center">
  <a href="#english">English</a> · <a href="#русский">Русский</a>
</p>

---

<a name="english"></a>
## 🇬🇧 English

**CursorFlow** adds subtle, zero-lag pendulum tilt physics (inspired by Screen Studio) to your Windows mouse cursor without position inertia or input lag. Built purely on Win32 / .NET Framework (`csc.exe`, zero external dependencies).

<p align="center">
  <img src="assets/screenshot-en.png" width="460" alt="CursorFlow interface (English)" />
</p>

### Features
- **Smooth pendulum physics** — dedicated high-refresh render thread (up to 240 Hz), zero input lag, micro-squish on click.
- **Ultra-lightweight** — ~0.2% CPU and ~20 MB RAM while minimized to tray.
- **Anti-cheat friendly** — no DLL injection, no memory reading, no `SetWindowsHookEx`.
- **Smart auto-pause** — automatically pauses in fullscreen games and restores the native cursor during `Alt+Tab`, Start Menu, and Windows overlays.
- **Hide from screenshots & auto-hide** — uses `WDA_EXCLUDEFROMCAPTURE` (hidden in `Win+Shift+S` / captures) and fades out when idle.
- **Custom & animated cursors** — supports `.png`, `.ico`, `.cur`, plus animated **`.gif`** and Windows **`.ani`** cursors with automatic hotspot detection.
- **Modern compact UI** — 4 themes (`Dark`, `SteamPulse`, `Light`, `System`), built-in HSV/RGB color picker, vector cursor styles (`Minimal`, `MacOS`, `Modern`, `Stealth`).
- **Extensible localization** — add a new language by dropping a single `.lang` file into `locales/`.

### Build
No installations required — Windows ships with `csc.exe`:
```bat
build.bat        :: Windows x64 -> CursorFlow.exe
build_arm64.bat  :: Windows ARM64 (AnyCPU) -> CursorFlow-arm64.exe
```
Compiles `src\*.cs` in ~1 second.

### Emergency cursor restore
If you ever need to force-restore the default Windows cursor:
```bat
CursorFlow.exe --restore
```
or run `restore_cursor.bat`.

### Hotkey
- `Ctrl+Alt+M` — toggle CursorFlow on/off globally.

---

<a name="русский"></a>
## 🇷🇺 Русский

**CursorFlow** добавляет курсору Windows плавную физику маятника (как в Screen Studio, без input lag и инерции смещения). Написан на чистом Win32 / .NET Framework (`csc.exe`, без внешних зависимостей и установок).

<p align="center">
  <img src="assets/screenshot-ru.png" width="460" alt="Интерфейс CursorFlow (Русский)" />
</p>

### Возможности
- **Плавная физика маятника** — выделенный поток отрисовки (до 240 Гц), ноль задержки ввода, микро-сжатие при клике.
- **Сверхлёгкий** — ~0.2% CPU и ~20 МБ RAM в фоне (в трее).
- **Безопасен для античитов** — никаких DLL-инъекций, чтения памяти процессов и `SetWindowsHookEx`.
- **Умная автопауза** — автоматически ставится на паузу в полноэкранных играх и мгновенно возвращает системный курсор в `Alt+Tab`, меню «Пуск» и системных оверлеях.
- **Скрытие на скриншотах и автоскрытие** — использует `WDA_EXCLUDEFROMCAPTURE` (не попадает в `Win+Shift+S`) и плавно исчезает при бездействии.
- **Свои и живые курсоры** — поддержка `.png`, `.ico`, `.cur`, а также анимированных **`.gif`** и Windows **`.ani`** курсоров с автоматическим определением точки клика (`hotspot`).
- **Компактный современный интерфейс** — 4 темы (`Тёмная` с белым акцентом, `SteamPulse`, `Светлая`, `Как в системе`), встроенный HSV/RGB пикер цвета и 4 векторных стиля (`Minimal`, `MacOS`, `Modern`, `Stealth`).
- **Простая локализация** — чтобы добавить новый язык, достаточно положить один `.lang`-файл в папку `locales/`.

### Сборка
Ничего дополнительно ставить не нужно — используется встроенный компилятор Windows `csc.exe`:
```bat
build.bat        :: Windows x64 -> CursorFlow.exe
build_arm64.bat  :: Windows ARM64 (AnyCPU) -> CursorFlow-arm64.exe
```
Компилирует `src\*.cs` примерно за 1 секунду.

### Аварийное восстановление системного курсора
Если нужно принудительно вернуть стандартный курсор Windows:
```bat
CursorFlow.exe --restore
```
или запустите `restore_cursor.bat`.

### Горячая клавиша
- `Ctrl+Alt+M` — быстро включить/выключить CursorFlow.

### Contributing Translations / Как добавить перевод
1. Copy `locales/en.lang` to `locales/<lang_code>.lang`.
2. Update `lang.name=<Native Language Name>` and translate the values.
3. Open a Pull Request!

## License
[MIT](LICENSE)
