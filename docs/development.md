# Сборка из исходников

Нужен [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone https://github.com/mihailkotovski/DynamicIsland.git
cd DynamicIsland
dotnet run -c Release
```

## Сборка одного EXE со встроенным .NET

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

## Проверки

```powershell
dotnet run --project Tests/DynamicIsland.Tests.csproj -c Release
```

Проверяются таймер и приоритет звонка, выбор монитора, откат обновления, отслеживание операций, поиск текста с имитацией HTTP, караоке, микшер и разметка WPF. Аргументы `-- --render --devices` дополнительно сохраняют PNG в папке сборки тестов и проверяют обнаружение устройств и подписку на громкость без изменения звука.

## Выпуск новой версии

Релиз собирает GitHub Actions ([release.yml](../.github/workflows/release.yml)) — замените X.Y.Z на номер новой версии.

```bash
git tag -a vX.Y.Z -m "- Страница обновления
- Кольцо загрузки в пилюле"
git push origin vX.Y.Z
```

Сообщение тега становится описанием релиза, а его строки, начатые с `- `, остров показывает на странице обновления под «Что нового» (не больше шести). У тега без сообщения описание пишет GitHub, и списка на странице не будет.

## Шрифты

Текст и часть системных значков используют SF Pro и SF Symbols. Файлы лежат в [Fonts](../Fonts/) и встраиваются в exe при сборке. Шрифт и символы принадлежат Apple и распространяются на условиях её лицензии. Без этих файлов текст рисуется Segoe UI, а значки из шрифта недоступны. Иконки строк меню и настроек рисуются векторно и от шрифта не зависят.

## Модели наушников

Наушники и колонка в уведомлении о заряде — кадры поворота готовых 3D-моделей с [Sketchfab](https://sketchfab.com), отрендеренные в Blender: по 81 кадру через 2° в [Gadgets](../Gadgets/), они тоже встраиваются в exe. Модели распространяются по лицензии [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/):

- вкладыши — [«AirPods (3ᵉ génération)»](https://sketchfab.com/3d-models/airpods-3e-generation-ed331e742ab944e683dcddd59ab0713e), автор [polyman](https://sketchfab.com/Polyman_3D); кейс убран;
- накладные — [«Airpods max sky blue»](https://sketchfab.com/3d-models/airpods-max-sky-blue-3d0643db08fc4ef89bda55a74077ece4), автор [polyman](https://sketchfab.com/ely.haddad); перекрашены в серебро;
- колонка — [«JBL Charge 3 speaker»](https://sketchfab.com/3d-models/jbl-charge-3-speaker-661f85fe3e4048f59785b2a75ffa52f8), автор [Aleksei Rozumnyi](https://sketchfab.com/Aleksei.Rozumnyi).

Чтобы перерендерить кадры, скачайте модель в glTF, распакуйте и запустите Blender 5 (кадры сделаны в 5.2):

```bash
blender --background --factory-startup --python Gadgets/render.py -- путь/к/scene.gltf earbuds Gadgets/Earbuds.png
```

Вместо `earbuds` — `headphones` или `speaker`; поза покоя, свет и экспозиция каждой модели заданы в начале скрипта.

## Отладка

```bash
DynamicIsland.exe --view MediaBig
DynamicIsland.exe --timer 90
DynamicIsland.exe --headset 70 --view Headset
```

`--view` закрепляет одно состояние острова (`Idle`, `Mixer`, `Modes`, `Activities`, `Activity`, `Karaoke`, `Media`, `Timer`, `Record`, `Volume`, `Charge`, `Headset`, `Focus`, `Toast`, `Notice`, `MediaBig`, `IdleBig`, `TimerBig`, `TimerSet`, `RecordBig`, `RecordSet`, `Menu`, `Settings`, `Lyrics`, `Look`, `Shelf`, `Weather`, `Place`, `Qr`, `Update`, `Loading`), `--timer` сразу запускает отсчёт на указанное число секунд, `--headset` показывает уведомление о заряде наушников с указанным процентом (`--gadget Headphones` или `Speaker` меняет модель).

Необработанные ошибки пишутся в `%TEMP%\DynamicIsland.log`.

## Как устроено

<details>
<summary>Какой файл за что отвечает</summary>

| Файл | За что отвечает |
| --- | --- |
| `MainWindow.xaml`, `MainWindow.xaml.cs` | Разметка всех состояний острова; окно, выбор состояния и переход к нему |
| `MainWindow.Shape.cs`, `MainWindow.Transitions.cs` | Форма острова и пузыря; переходы между состояниями (страницы меню сдвигаются вбок, строки въезжают по очереди) |
| `MainWindow.Pointer.cs` | Указатель и жесты |
| `MainWindow.Media.cs`, `MainWindow.Seek.cs`, `MainWindow.Lyrics.cs` | Плеер: трек, обложка и полоски, перемотка, текст песни |
| `MainWindow.Timer.cs`, `MainWindow.Shelf.cs`, `MainWindow.Menu.cs` | Таймер и пузырь, полка, меню со страницами настроек, оформления и обновления |
| `MainWindow.Bass.cs`, `BassMotion.cs`, `BassMascot.cs` | Положение и анимация кота Баса, реакция на ритм, отрисовка ушей и мордочки |
| `MainWindow.Status.cs`, `MainWindow.Notices.cs` | Часы, громкость, зарядка, наушники, «Не беспокоить»; уведомления |
| `MainWindow.Headset.cs` | Уведомление о заряде наушников при подключении и низком заряде |
| `Spring.cs` | Пружина, на которой построено каждое движение |
| `FrameLoop.cs`, `DelayedAction.cs`, `Motion.cs`, `Visuals.cs` | Покадровый цикл, отложенное действие и общие помощники анимации и рисования |
| `Goo.cs` | Чёрное тело острова: пилюля, пузырь и перемычка, которая тянется между ними и рвётся; ободок и его вспышки, пока звонит таймер |
| `Squircle.cs` | Контур со сглаженными углами: скругление плавно выходит из прямой, как у Apple |
| `Icon.cs`, `MenuArt.cs` | Векторные иконки меню оживают при открытии и наведении на строку. Они учитывают настройку анимаций Windows. Для системных индикаторов используются SF Symbols с переходами между состояниями громкости, Wi-Fi и VPN |
| `MediaService.cs`, `CoverPalette.cs` | Текущий трек через системную медиасессию (GSMTC), выбор между несколькими приложениями; цвета из обложки |
| `Cover.cs` | Обложка: новая выталкивает старую в сторону, куда листается плейлист |
| `Skip.cs` | Треугольники кнопок «назад» и «вперёд», которые сдвигаются на одно место по нажатию |
| `SourceApp.cs` | Приложение, в котором играет музыка: переход к его окну, имя, его процессы |
| `LyricsService.cs`, `LyricsCatalogues.cs`, `KaraokeView.xaml` | Поиск, кеш и синхронизация текста, полный текст с перемоткой |
| `MixerView.xaml`, `AudioService.cs` | Общий уровень, звук процессов и события громкости |
| `ModesView.xaml`, `Native.Displays.cs`, `MainWindow.Display.cs` | Экран, режимы, скрытие за краем |
| `ActivitiesView.xaml`, `ActivityService.cs`, `MainWindow.Activities.cs` | Прогресс файловых операций и загрузок |
| `IslandStyles.xaml` | Общие стили, цвета и шаблоны элементов управления |
| `Lyric.cs` | Строка текста в плеере, которая заливается светом, пока её поют; точки на проигрышах |
| `MainWindow.PointerLyric.cs`, `PointerLyric.cs` | Строка у курсора: летает рядом с указателем в перспективе; рисуется системным композитором в неподвижном окне на весь экран, буквы — куски одной картинки строки |
| `DesktopComposition.cs`, `DrawingSurfaces.cs` | Слой системного композитора поверх окна и перенос картинки WPF в его поверхность через Direct3D 11 |
| `SpectrumService.cs`, `SpectrumAnalyzer.cs` | Захват вывода звука и разложение по частотам |
| `Equalizer.cs`, `Aura.cs` | Полоски и подсветка плеера |
| `AudioService.cs`, `CoreAudio.cs` | Громкость — общая и отдельного приложения — и смена устройства вывода; объявления интерфейсов Core Audio |
| `Headset.cs` | Заряд Bluetooth-наушников |
| `Gadget.cs` | Наушники и колонка в уведомлении о заряде: кадр поворота по углу из листов в `Gadgets`, соседний подмешивается для плавности |
| `NetworkService.cs` | Состояние сети и VPN |
| `MainWindow.Record.cs`, `ObsService.cs` | Запись OBS в острове и пузыре; связь с OBS по WebSocket: подключение с паролем из настроек OBS, состояние записи, сцена, команды |
| `MainWindow.Weather.cs`, `WeatherService.cs` | Погода в раскрытых часах и на своей странице; место от Windows, прогноз с Open-Meteo |
| `MainWindow.Qr.cs`, `QrReader.cs`, `AreaPicker.cs` | QR-код с экрана: снимок всех мониторов или обведённой области и разбор библиотекой ZXing.Net; результат в буфер и в уведомление |
| `Countdown.cs`, `Alarm.cs`, `Ring.cs`, `Digits.cs` | Отсчёт, звонок, кольцо и перелистывание цифр |
| `Settings.cs`, `Autostart.cs`, `Toggle.cs` | Настройки и оформление из меню, автозапуск, переключатель |
| `Updater.cs` | Проверка последнего релиза на GitHub, загрузка exe и замена им запущенного |
| `RowList.cs` | Строки меню и подсветка, которая перетекает между ними за курсором |
| `Native.cs` | Win32: поверх всех окон, полноэкранный режим, батарея, клавиши громкости и треков |

</details>
