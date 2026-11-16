# CheckLore — Справочник багов, фич и технических терминов

**Файл:** `CHECKLORE_DICTIONARY.md`  
**Версия:** 1.1  
**Проект:** CheckLore — нативная доска на C#/.NET 9 + Avalonia 12.1.5  
**Платформа:** Windows x64 (первая), кросс-платформенность — позже  
**Рабочая папка:** `S:\CheckLore`  
**Обновлено:** 2026-11-16

---

> ## ВНИМАНИЕ ДЛЯ OPENCODE
>
> Если пользователь упоминает слово **«Словарь»** (Dictionary) или ссылается на **ID** (например, «баг как в `VIS-012`»), ты **ОБЯЗАН** прочитать этот файл, найти соответствующий ID и использовать колонку **«Вероятные причины и что искать»** и **«Ключевые слова для поиска»**, чтобы найти проблему в коде.
>
> **Обязательный протокол:**
> 1. Найди ID в таблице нужной категории.
> 2. Прочитай человеческое и техническое описание.
> 3. Выполни `grep`/поиск по ключевым словам в `S:\CheckLore`.
> 4. Сверься с разделом **«Карта сущностей CheckLore»** — там указаны файлы и классы.
> 5. Если симптомов несколько, проверь связанные ID (например, `AVA-001` → `VIS-02`, `VIS-05`, `UX-04`).
> 6. После исправления обнови раздел **«История изменений словаря»**: добавь фактическую причину, commit и дату.
>
> **Нельзя:** угадывать причину без чтения кода; менять существующие ID; удалять старые записи.  
> **Можно:** добавлять новые ID, уточнять причины, дополнять ключевые слова.

---

## Содержание

- [0. Как пользоваться словарём](#0-как-пользоваться-словарём)
- [1. Быстрый индекс: человеческая фраза → ID](#1-быстрый-индекс-человеческая-фраза--id)
- [2. VIS — визуальные баги](#2-vis--визуальные-баги)
- [3. UX — взаимодействие](#3-ux--взаимодействие)
- [4. LOGIC — логика и состояние](#4-logic--логика-и-состояние)
- [5. PERF — производительность](#5-perf--производительность)
- [6. CRASH — падения и исключения](#6-crash--падения-и-исключения)
- [7. DATA — хранение и JSON](#7-data--хранение-и-json)
- [8. AVA — специфика Avalonia](#8-ava--специфика-avalonia)
- [9. Карта сущностей CheckLore](#9-карта-сущностей-checklore)
- [10. Диагностические сценарии](#10-диагностические-сценарии)
- [11. English Translation / Cross-Reference](#11-english-translation--cross-reference)
- [12. История изменений словаря](#12-история-изменений-словаря)

---

## 0. Как пользоваться словарём

### 0.1. Для человека

Вы описываете то, что видите, своими словами. Технические термины знать не нужно.

Примеры:

- «карточка есть в списке, но на доске её не видно» → `AVA-001`, `VIS-02`;
- «при перетаскивании всё дёргается» → `UX-03`, `PERF-01`;
- «при захвате карточки все остальные темнеют» → `UX-04`;
- «в светлой теме белый текст на белом» → `VIS-07`;
- «после перезапуска пропали настройки» → `DATA-06`;
- «процесс появляется в диспетчере и исчезает» → `CRASH-04`, `CRASH-01`;
- «стекло слишком тёмное, текст не читается» → `VIS-04`;
- «у диалога системная рамка» → `VIS-08`, `AVA-011`.

Достаточно назвать ID или просто описать симптом — ИИ обязан открыть словарь и сопоставить.

### 0.2. Для ИИ: как искать

1. **Определи категорию** по симптому:

| Симптом | Категория |
|---|---|
| мерцает, не тот цвет, обрезано, прозрачно, не видно | `VIS` |
| не нажимается, уходит фокус, дёргается, неудобно | `UX` |
| данные изменились, а UI нет; сохранилось не то; удалилось лишнее | `LOGIC` |
| фризы, долго грузится, память, CPU, GPU | `PERF` |
| упало, вылетело, белый экран, процесс исчез | `CRASH` |
| JSON, board_log, тома, настройки, пути, кодировка | `DATA` |
| `x:DataType`, `CompiledBindings`, `ItemsControl`, `Canvas`, `TransparencyLevelHint` | `AVA` |

2. **Найди ID** в таблице.
3. **Извлеки ключевые слова** из последней колонки.
4. **Ищи по коду**: `grep`, `Select-String`, `ast_grep_search`.
5. **Сверься с картой сущностей** (раздел 9): файл → класс → ответственность.
6. **Проверь связанные ID** — один визуальный симптом часто имеет две причины.
7. **После фикса** допиши фактическую причину в историю (раздел 12).

### 0.3. Легенда критичности

| Уровень | Значение | Что делать |
|---|---|---|
| **Critical** | Падение, потеря данных, блокировка запуска или работы | Исправлять немедленно, до любых косметических правок |
| **Major** | Заметный дефект, есть обход, но он раздражает | Исправлять в текущей итерации |
| **Minor** | Косметика, редкий сценарий, неудобство | Можно отложить, но зафиксировать |

### 0.4. Правила ID

- Формат: `КАТЕГОРИЯ-НОМЕР`, например `VIS-01`, `AVA-001`.
- Ведущие нули не создают новый ID: `VIS-012` читается как `VIS-12`. Для `AVA` канонический формат — три цифры (`AVA-001`).
- Номера **не переиспользуются**. Удалённый баг остаётся в истории со статусом Fixed.
- Новые ID добавляются в конец категории.
- Если баг затрагивает две категории, создаётся один основной ID и связанные ссылки.
- В commit message желательно указывать ID: `fix(AVA-001): ensure cards are added to CardsLayer`.

### 0.5. Связанные ID

В таблицах встречается колонка «Вероятные причины». Если причина относится к другой категории, рядом указан ID. Проверяй всю цепочку, а не только первый симптом.

---

## 1. Быстрый индекс: человеческая фраза → ID

| Как это выглядит для человека | ID |
|---|---|
| «Карточка есть в данных, но на экране её нет» | `AVA-001`, `VIS-02` |
| «Всё мерцает, мигает, белые вспышки» | `VIS-01` |
| «Доска прозрачная, видно рабочий стол» | `VIS-03` |
| «Стекло тёмное/мутное, текст не читается» | `VIS-04` |
| «Линии связей поверх карточек» | `VIS-05` |
| «Цвет из другой темы» | `VIS-06` |
| «Белый текст на белом фоне» | `VIS-07` |
| «У окна/диалога системная рамка» | `VIS-08`, `AVA-011` |
| «В диалоге две одинаковые надписи» | `VIS-09` |
| «Иконки в тулбаре не видны» | `VIS-10` |
| «По краям стекла полосы/ступеньки» | `VIS-11` |
| «Свечение карточки не то» | `VIS-12` |
| «При масштабе UI всё размыто» | `VIS-13` |
| «Длинный текст обрезается» | `VIS-14` |
| «Кнопка не нажимается» | `UX-01` |
| «Клик не ставит фокус, ввод не работает» | `UX-02` |
| «Карточка дёргается при перетаскивании» | `UX-03`, `PERF-01` |
| «При захвате темнеют все карточки» | `UX-04` |
| «Скролл не работает/прыгает» | `UX-05` |
| «Контекстное меню не там» | `UX-06` |
| «Горячие клавиши не работают» | `UX-07` |
| «Двойной клик не открывает редактор» | `UX-08` |
| «Ресайз мимо курсора» | `UX-09` |
| «Магнит/сетка мешает» | `UX-10` |
| «Enter/Esc не работают в подтверждении» | `UX-11` |
| «Тулбар перекрывает контент» | `UX-12` |
| «Данные изменились, UI нет» | `LOGIC-01` |
| «Сохранилось старое значение» | `LOGIC-02` |
| «Удалилась не та карточка» | `LOGIC-03` |
| «Карточки дублируются» | `LOGIC-04` |
| «Связь осталась после удаления» | `LOGIC-05` |
| «Позиция/размер не сохраняются» | `LOGIC-06` |
| «Фильтр не сбрасывается» | `LOGIC-07` |
| «Undo/Redo не то» | `LOGIC-08` |
| «Тема/язык не применились ко всем окнам» | `LOGIC-09` |
| «Чек-лист не обновляет статус» | `LOGIC-10` |
| «Переключение доски теряет изменения» | `LOGIC-11` |
| «Фризы при drag» | `PERF-01` |
| «Долгая загрузка» | `PERF-02` |
| «Память растёт» | `PERF-03` |
| «Layout прыгает» | `PERF-04` |
| «Стекло грузит GPU» | `PERF-05` |
| «CPU занят при простое» | `PERF-06` |
| «Много карточек → виснет» | `PERF-07` |
| «Сохранение фризит» | `PERF-08` |
| «Картинки едят память» | `PERF-09` |
| «Падает при старте» | `CRASH-01`, `CRASH-02`, `CRASH-04` |
| «`XamlParseException`» | `CRASH-02` |
| «`NullReferenceException` в окне» | `CRASH-03` |
| «Процесс исчез» | `CRASH-04` |
| «Завис намертво» | `CRASH-05` |
| «`IOException` при сохранении» | `CRASH-06` |
| «Нет доступа к workspace» | `CRASH-07` |
| «`OutOfMemoryException`» | `CRASH-08` |
| «Падение Acrylic на GPU» | `CRASH-09` |
| «Кракозябры в JSON» | `DATA-01` |
| «Пропали тома» | `DATA-02` |
| «board_log не пишется» | `DATA-03` |
| «Остались `.tmp`» | `DATA-04` |
| «Electron и C# видят разное» | `DATA-05` |
| «Настройки сбрасываются» | `DATA-06` |
| «Открылась не та доска» | `DATA-07` |
| «Картинки пропали после переноса» | `DATA-08` |
| «Бэкапы не создаются» | `DATA-09` |
| «Битый JSON → пустая доска» | `DATA-10` |
| «Кириллица в путях ломается» | `DATA-11` |
| «`x:DataType`/CompiledBindings» | `AVA-002` |
| «`Canvas.Left/Top` не применяются» | `AVA-003` |
| «`ItemsControl` пустой» | `AVA-004` |
| «`TransparencyLevelHint` не работает» | `AVA-005` |
| «Acrylic не рендерится» | `AVA-006` |
| «Стиль не применяется» | `AVA-007` |
| «`FindControl` вернул null» | `AVA-008` |
| «UI из фонового потока» | `AVA-009` |
| «Ресурс не найден» | `AVA-010` |
| «Декорации окна» | `AVA-011` |
| «`Interaction.Behaviors` не резолвится» | `AVA-012` |
| «Ошибки Binding в логе» | `AVA-013` |
| «`RenderTransform` смещает hit test» | `AVA-014` |

## 2. VIS — визуальные баги

Всё, что видно глазами: мерцание, наложения, цвета, прозрачность, обрезка, тени, иконки, границы.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `VIS-01` | «Всё мерцает и мигает: при скролле, перетаскивании, смене темы. Иногда виден белый или чёрный кадр.» | UI flicker / full visual-tree invalidation / transparent composition. Полная перерисовка дерева или пересоздание контролов на каждый кадр. | `InvalidateVisual()` в `DispatcherTimer` каждые 60 мс; пересоздание `CardControl` вместо обновления; `WindowTransparencyLevel.Transparent` и прозрачный `Background`; `SetCardsPerfMode` массово меняет `Opacity`; таймер `LinksLayer` не останавливается; смена `ThemeVariant` вызывает повторный `Apply`. | `InvalidateVisual`, `DispatcherTimer`, `Opacity`, `TransparencyLevelHint`, `SetPerfMode`, `Children.Clear`, `ThemeService.Apply` | Major |
| `VIS-02` | «Карточка есть в списке или JSON, но на доске её не видно. Иногда её можно случайно найти мышью.» | Control exists in the visual tree but is clipped, offscreen, zero-sized, transparent or covered. | `Canvas.Left/Top` = `NaN`, `0` или за пределами `Board.Width/Height`; `Width/Height` = 0; `IsVisible=false`; `Opacity=0` после perf mode; `CardRoot.Background=null` и стекло не отрисовалось; карточка добавлена в `FramesLayer`; `FramesLayer` выше `CardsLayer`; `ClipToBounds=true` у родителя; `RenderTransform` увёл за экран; `DataContext` не установлен → пустой шаблон. | `Children.Add`, `CardControl`, `Canvas.SetLeft`, `Canvas.SetTop`, `_cardsLayer`, `Bounds`, `IsVisible`, `Opacity`, `ZIndex`, `ClipToBounds`, `DataContext` | Critical |
| `VIS-03` | «Доска или рабочая область просвечивает: видно рабочий стол, обои или окна под приложением.» | Transparency leaks through the board floor; the floor surface is not opaque. | `WindowTransparencyLevel.Transparent`; `Background="Transparent"` у `CanvasRoot` или `BoardCanvas`; `AppBoardBg` с альфой меньше 255; `AcrylicBlur` на фоне доски; Liquid Glass применён к «полу»; `Opacity` у `BoardCanvas`. | `TransparencyLevelHint`, `WindowTransparencyLevel`, `Background="Transparent"`, `AppBoardBg`, `BoardBg`, `AcrylicBlur`, `CanvasRoot`, `Opacity` | Critical |
| `VIS-04` | «Стекло слишком тёмное или мутное, текст на панелях плохо читается. В светлой теме панели почти чёрные.» | Acrylic tint/blur/opacity mismatch; glass resources not adapted to the active theme. | `GlassOpacity` = 72 и выше; `TintOpacity`/`TintColor` не пересчитаны для светлой темы; `GlassResources.axaml` не обновлён; `AcrylicInteractiveSurface.Material` держит старый цвет; `AppPanel` с высокой альфой; `Foreground` не переключён. | `GlassOpacity`, `TintOpacity`, `TintColor`, `BlurRadius`, `AcrylicInteractiveSurface`, `GlassResources`, `ApplyGlassResources`, `AppPanel` | Major |
| `VIS-05` | «Линии связей рисуются поверх карточек, под ними или мигают.» | Z-order of `LinksLayer` vs `CardsLayer`; redraw timing. | `LinksLayer` объявлен после `CardsLayer`; `ZIndex`; `IsHitTestVisible`; `LinksLayer.Update` вызывается до изменения `Canvas.Left/Top`; таймер анимации не перезапускается; `Width/Height` слоя не совпадают с доской. | `LinksLayer`, `ZIndex`, `IsHitTestVisible`, `UpdateLinks`, `InvalidateVisual`, `_linksLayer` | Major |
| `VIS-06` | «В одной из тем элемент остался цветом из другой темы: кнопка, рамка, текст, фон.» | Hardcoded brush instead of a dynamic theme resource. | `Brush.Parse("#...")`, `new SolidColorBrush(...)`, локальное значение `Background`/`Foreground`; конвертер `CssColor`; ресурс задан в `App.axaml` статически; `StaticResource` вместо `DynamicResource`. | `Brush.Parse`, `SolidColorBrush`, `#`, `DynamicResource`, `StaticResource`, `ThemeService`, `CssColor`, `AppAccent` | Major |
| `VIS-07` | «Белый текст на белом фоне или тёмный на тёмном.» | Contrast failure; foreground not inherited or not updated after theme change. | `Foreground="White"`; `TextBlock` внутри панели с локальным цветом; `IsEnabled=false` плюс `Opacity`; тема переключилась, а окно или диалог не обновились; `ThemeVariant` не выставлен. | `Foreground`, `Opacity`, `IsEnabled`, `ThemeVariant`, `TextBlock`, `ThemeService.Apply` | Major |
| `VIS-08` | «У окна или диалога появилась системная рамка и заголовок Windows.» | Native window chrome not disabled; custom chrome incomplete. | `SystemDecorations=Full`; `WindowDecorations.Full`; `ExtendClientAreaToDecorationsHint=false`; новый `Window` без настроек; `MessageBox` с дефолтными параметрами. | `SystemDecorations`, `WindowDecorations`, `ExtendClientAreaToDecorationsHint`, `CanResize`, `Title`, `MessageBoxCustomParams` | Major |
| `VIS-09` | «В диалоге подтверждения две одинаковые надписи: заголовок и вопрос.» | Duplicate title/content in a custom message box. | `MessageBoxCustomParams.Title` и `Content` содержат один текст; свой `TextBlock` плюс `Title`; шаблон `ConfirmDialog` дублирует заголовок. | `MessageBoxCustomParams`, `Content`, `Title`, `MessageBoxHelper`, `ConfirmDialog` | Minor |
| `VIS-10` | «Иконки в тулбаре не видны: пустые квадраты, точки или ничего.» | Icon font/glyph missing; invalid `Geometry`; incompatible icon pack. | `IconPacks.Avalonia` на Avalonia 12 → `MissingMethodException`; `FontFamily` без нужного глифа; `Path.Data` пустой или битый; `Foreground` совпадает с фоном; `Width/Height=0`; `Opacity=0`. | `Icons.axaml`, `Path`, `Data`, `IconPacks`, `FontFamily`, `tb-icon`, `Geometry` | Critical |
| `VIS-11` | «По краям стеклянных панелей полосы, ступеньки, размытие вылезает за скругление.» | Acrylic surface clipping and corner-radius mismatch. | `ClipToBounds=false`; `CornerRadius` у surface и `Border` разные; surface больше контейнера; `Margin`/`Padding`; особенность GPU-драйвера. | `CornerRadius`, `ClipToBounds`, `AcrylicInteractiveSurface`, `Margin`, `Padding` | Minor |
| `VIS-12` | «Свечение карточки слишком яркое, не того цвета или пропало.» | Glow/box-shadow not synced with theme or status. | `GlowEnabled`, `GlowGradientEnabled`; `BoxShadow`; `Effect`; цвет статуса из `StatusToColorConverter`; `CardGlow` в настройках. | `GlowEnabled`, `GlowGradientEnabled`, `BoxShadow`, `Effect`, `StatusToColorConverter`, `CardGlow` | Minor |
| `VIS-13` | «При увеличении масштаба UI шрифты размытые, элементы съезжают, границы неровные.» | DPI scaling / layout rounding / transform vs layout. | Масштаб через `RenderTransform`; отсутствует `LayoutTransform`; `UseLayoutRounding=false`; фиксированные `FontSize`; `Width/Height` в пикселях. | `LayoutTransform`, `RenderTransform`, `UiScale`, `LayoutRounding`, `FontSize`, `UiFontSize` | Major |
| `VIS-14` | «Длинный текст в карточке обрезается или наезжает на другие элементы.» | Text trimming/wrapping/clipping. | `TextWrapping=NoWrap`; `TextTrimming=None`; `MaxHeight`; `ClipToBounds`; фиксированная высота `Grid`; `TextBlock` без `MinWidth`. | `TextTrimming`, `TextWrapping`, `MaxHeight`, `ClipToBounds`, `TextBlock` | Minor |
| `VIS-15` | В«Р’ РѕРєРЅРµ РІС‹Р±РѕСЂР° С†РІРµС‚Р° (РїР°Р»РёС‚СЂР° СЃРІСЏР·РµР№) РІРєР»Р°РґРєР° вЂњРџР°Р»РёС‚СЂР°вЂќ РїСѓСЃС‚Р°СЏ: РІРёРґРЅРѕ С‚РѕР»СЊРєРѕ С‚С‘РјРЅСѓСЋ РѕР±Р»Р°СЃС‚СЊ РёР»Рё РѕРґРёРЅ РєРІР°РґСЂР°С‚РёРє, С†РІРµС‚РѕРІ РЅРµС‚.В» | Color picker palette grid rendered but cells collapsed to zero (content 0x0) because global `ListBoxItem` padding/margin applied to `ColorView` palette items inside `FlyoutPresenter`. | Р“Р»РѕР±Р°Р»СЊРЅС‹Р№ СЃС‚РёР»СЊ `ListBoxItem` (`Padding/Margin/Min*`) РІ `AppStyles.axaml` СЃР¶РёРјР°РµС‚ СЏС‡РµР№РєРё РїР°Р»РёС‚СЂС‹; Сѓ `ColorView`/РїР°Р»РёС‚СЂС‹ РІ popup РЅРµС‚ РїСЂРµРґРєР° `ColorView` РґР»СЏ СѓР·РєРѕРіРѕ СЃРµР»РµРєС‚РѕСЂР°. РџСЂРѕРІРµСЂРёС‚СЊ `ColorView`/`ColorPicker` С€Р°Р±Р»РѕРЅ, `PaletteColors`, `UniformGrid`, С„Р°РєС‚РёС‡РµСЃРєРёРµ `Bounds` СЏС‡РµРµРє; СѓР±РµРґРёС‚СЊСЃСЏ, С‡С‚Рѕ РїРѕРґРєР»СЋС‡РµРЅР° С‚РµРјР° `Avalonia.Controls.ColorPicker`. | `ColorPicker`, `ColorView`, `IsColorPaletteVisible`, `PaletteColors`, `ListBoxItem`, `Padding`, `FlyoutPresenter.nopadding`, `UniformGrid`, `FullColorPalette`, `AppStyles.axaml` | Major |
| `VIS-16` | В«РќР° СЃРІРµС‚Р»РѕР№ С‚РµРјРµ (РЅР°РїСЂРёРјРµСЂ, вЂњРЎРµРїРёСЏвЂќ) РѕРєРЅРѕ вЂњРЎРѕР·РґР°С‚СЊ РґРѕСЃРєСѓвЂќ С‚С‘РјРЅРѕРµ: РїРѕР»СЏ РІРІРѕРґР°/С„РѕРЅ/РєРЅРѕРїРєРё РЅРµ СЃРѕРѕС‚РІРµС‚СЃС‚РІСѓСЋС‚ С‚РµРјРµ.В» | Dialog uses hardcoded dark/glass brushes instead of theme resources. | `CreateBoardDialog.axaml`: С„РёРєСЃРёСЂРѕРІР°РЅРЅС‹Рµ `Background/BorderBrush` РєР°СЂС‚РѕС‡РєРё, РїРѕР»РµР№ Рё РєРЅРѕРїРѕРє (`#FA14161C`, `#10FFFFFF` Рё С‚.Рї.). РџСЂРѕРІРµСЂРёС‚СЊ РїСЂРёРІСЏР·РєРё Рє `AppPanel/AppPanel2/AppBorder/AppText/AppAccent`. | `CreateBoardDialog`, `AppPanel`, `AppPanel2`, `AppBorder`, `dialog-field`, `DynamicResource`, `ThemeService` | Major |
| `VIS-17` | В«Р’РѕРєСЂСѓРі РѕРєРЅР° вЂњРЎРѕР·РґР°С‚СЊ РґРѕСЃРєСѓвЂќ РІРёРґРЅР° Р±РµР»Р°СЏ/С‡С‘СЂРЅР°СЏ СЃРёСЃС‚РµРјРЅР°СЏ СЂР°РјРєР° (РїСЂСЏРјРѕСѓРіРѕР»СЊРЅРёРє) РІ Р·Р°РІРёСЃРёРјРѕСЃС‚Рё РѕС‚ С‚РµРјС‹ вЂ” РІС‹РіР»СЏРґРёС‚ РєР°Рє РІРёР·СѓР°Р»СЊРЅС‹Р№ Р±Р°Рі.В» | Frameless transparent dialog rendered as opaque window surface, exposing system background in margin/shadow area. | `WindowDecorations="None"` + `TransparencyLevelHint="None"` РїСЂРё `Background="Transparent"`: СЃРёСЃС‚РµРјР° СЂРёСЃСѓРµС‚ РЅРµРїСЂРѕР·СЂР°С‡РЅС‹Р№ С„РѕРЅ РѕРєРЅР°. Р”Р»СЏ РєР°СЂС‚РѕС‡РєРё СЃ `Margin/BoxShadow` РЅСѓР¶РµРЅ `TransparencyLevelHint="Transparent"` (РёР»Рё РёРЅРѕР№ transparent hint). | `CreateBoardDialog`, `WindowDecorations`, `TransparencyLevelHint`, `Background="Transparent"`, `BoxShadow`, `Margin` | Minor |

### 2.1. Быстрая проверка визуальных багов

1. Открой `S:\CheckLore\CheckLore.App\Styles\AppStyles.axaml` и `GlassResources.axaml` — нет ли жёстко зашитых цветов.
2. Проверь `ThemeService.Apply` — все ли ресурсы пересчитываются.
3. Проверь порядок слоёв в `BoardCanvas.axaml`: `FramesLayer` → `LinksLayer` → `CardsLayer`.
4. Проверь `Background` у `CanvasRoot`, `BoardCanvas`, `CardRoot` — где нужна непрозрачность, там не должно быть `Transparent`.
5. Запусти приложение и переключи все 11 тем: `dark`, `light`, `sepia`, `nord`, `midnight`, `dracula`, `solarized`, `gruvbox`, `rosepine`, `liquid-glass`, `catppuccin`.

## 3. UX — взаимодействие

Всё, что связано с нажатиями, фокусом, перетаскиванием, скроллом, меню, горячими клавишами и удобством.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `UX-01` | «Кнопка, иконка или карточка не нажимается. Курсор меняется, но клик ничего не делает.» | Hit testing is blocked by an overlay or a non-hit-testable surface. | Прозрачный overlay с `IsHitTestVisible=true`; `Background=null` у `Border` (не участвует в hit test); `IsEnabled=false`; `ZIndex`; родитель обработал `PointerPressed` и поставил `e.Handled=true`; у нужного элемента `IsHitTestVisible=false`. | `IsHitTestVisible`, `Background="Transparent"`, `IsEnabled`, `ZIndex`, `PointerPressed`, `e.Handled` | Critical |
| `UX-02` | «Клик по карточке не ставит фокус, клавиатурный ввод не работает.» | Focus scope / `Focusable` / focus stolen by drag logic. | `Focusable=false`; drag logic перехватывает клик; `TextBox` не получил `Focus()`; `DataContextChanged` сбрасывает фокус; окно неактивно; фокус ушёл на `ScrollViewer`. | `Focus()`, `Focusable`, `FocusManager`, `PointerPressed`, `e.Handled` | Major |
| `UX-03` | «Карточка дёргается или залипает при перетаскивании, курсор уходит вперёд.» | Drag delta applied in the wrong coordinate space; snapping every move; layout invalidation. | `Canvas.SetLeft` на каждом `PointerMoved` плюс пересчёт layout; snap округляет; `RenderTransform` и `Canvas.Left` смешиваются; `PointerCaptureLost`; зум не учтён; `UpdateLinks` в том же кадре. | `PointerMoved`, `Canvas.SetLeft`, `Snap`, `_dragOffset`, `PointerCapture`, `RenderTransform`, `UpdateLinks` | Critical |
| `UX-04` | «При захвате одной карточки темнеют или меняются все карточки на доске.» | Global perf mode applies a faux-glass tint to every card. | `SetCardsPerfMode(true)` вызван без списка id; `SetPerfMode` меняет `Opacity`/фон у всех; сброс не происходит при отпускании; `CardGlass` отключается глобально. | `SetCardsPerfMode`, `SetPerfMode`, `_perfMode`, `Opacity`, `CardGlass` | Major |
| `UX-05` | «Скролл не работает, прыгает или сбрасывается в начало.» | `ScrollViewer` inside an infinite `Canvas`; wheel event handled elsewhere. | `Canvas` с `Width/Height=100000`; `ScrollViewer` измеряет бесконечность; `PointerWheelChanged` помечен `Handled`; `Offset` сбрасывается при `LoadBoard`; фокус уходит. | `ScrollViewer`, `Offset`, `PointerWheelChanged`, `Extent`, `Measure`, `Canvas` | Major |
| `UX-06` | «Контекстное меню появляется не там или не закрывается.» | Context menu placement/state. | `Placement=MousePoint` при трансформациях; `PlacementTarget` не задан; меню пересоздаётся; `StaysOpen=true`; несколько меню одновременно. | `ContextMenu`, `Placement`, `PlacementTarget`, `StaysOpen`, `ContextRequested` | Minor |
| `UX-07` | «Горячие клавиши не работают или срабатывают не те.» | Key bindings / focus / handled events / keyboard layout. | Фокус в `TextBox`; `KeyBinding` на другом окне; `e.Handled=true` раньше; русская раскладка и разница `Key` vs `PhysicalKey`; окно не активно. | `KeyBindings`, `KeyGesture`, `OnKeyDown`, `e.Handled`, `Hotkey` | Major |
| `UX-08` | «Двойной клик не открывает редактор карточки.» | `DoubleTapped` suppressed by pointer handling. | `PointerPressed` ставит `e.Handled=true`; drag threshold; `DoubleTapped` не подписан; карточка сдвинулась между кликами; `ClickCount` не проверяется. | `DoubleTapped`, `PointerPressed`, `ClickCount`, `e.Handled` | Major |
| `UX-09` | «Тянуть за угол неудобно, ресайз не попадает в курсор.» | Resize handle hit area / pointer capture / coordinate scaling. | Handle шириной 6 px; `IsHitTestVisible=false`; `PointerCaptureLost`; `MinWidth/MinHeight`; координаты не пересчитаны на зум; handle перекрыт карточкой. | `ResizeHandle`, `PointerPressed`, `Capture`, `MinWidth`, `MinHeight`, `_resizing` | Minor |
| `UX-10` | «Магнит или сетка мешает ставить карточки, нельзя отключить.» | Snap mode default / threshold / missing Off mode. | `BoardSnapMode` по умолчанию `Grid` или `Magnet`; `SnapThreshold` большой; нет `Off`; кнопка `#` не переключает режим. | `BoardSnapMode`, `Snap`, `Threshold`, `GridSize`, `Magnet`, `SnapButton` | Major |
| `UX-11` | «В подтверждении не работают Enter, Esc или кнопки.» | Default/cancel buttons and dialog result. | `IsDefault`/`IsCancel` не заданы; кастомный `MessageBox` не возвращает результат; фокус не на кнопке; `ShowDialog` вызван без `await`. | `ButtonDefinition`, `IsDefault`, `IsCancel`, `MessageBoxHelper`, `ShowDialog` | Major |
| `UX-12` | «Тулбар или меню перекрывает контент, уезжает при изменении размера.» | Grid rows / z-order / margins. | Toolbar в той же `Grid.Row`; отрицательный `Margin`; `ZIndex`; высота кастомного заголовка; `Padding` окна. | `Grid.Row`, `Margin`, `ZIndex`, `Toolbar`, `Menu` | Minor |
| `UX-13` | В«РџР°РїРєР°/РѕР±Р»Р°СЃС‚СЊ РІРѕРѕР±С‰Рµ РЅРµ РѕС‚РєСЂС‹РІР°РµС‚СЃСЏ РїРѕ РґРІРѕР№РЅРѕРјСѓ РєР»РёРєСѓ (РЅРё РїРѕ Р·Р°РіРѕР»РѕРІРєСѓ, РЅРё РїРѕ С‚РµР»Сѓ); РѕС‚РєСЂС‹С‚СЊ РјРѕР¶РЅРѕ С‚РѕР»СЊРєРѕ РѕР±С…РѕРґРѕРј, РµСЃР»Рё РѕРЅ РµСЃС‚СЊ.В» | Double-tap gesture broken because frame drag logic reparented the control or captured/handled pointer press too early, preventing `RouteFinished`/tap recognition. | Р’ `BoardCanvas.AttachFrameDrag`: `Children.Remove/Add` РЅР° `PointerPressed` РјРµРЅСЏРµС‚ РІРёР·СѓР°Р»СЊРЅРѕРµ РґРµСЂРµРІРѕ Рё РѕР±СЂС‹РІР°РµС‚ РјР°СЂС€СЂСѓС‚ Р¶РµСЃС‚Р°; РЅРµРјРµРґР»РµРЅРЅС‹Р№ `e.Pointer.Capture`/`e.Handled` РІ Р·Р°РіРѕР»РѕРІРєРµ Р±Р»РѕРєРёСЂСѓРµС‚ `DoubleTapped`. РџРѕРґРЅРёРјР°С‚СЊ РїРѕ Z РЅСѓР¶РЅРѕ С‡РµСЂРµР· `ZIndex`, Р·Р°С…РІР°С‚/drag РЅР°С‡РёРЅР°С‚СЊ РїРѕСЃР»Рµ РїРѕСЂРѕРіР° РґРІРёР¶РµРЅРёСЏ. РџСЂРѕРІРµСЂРёС‚СЊ `FrameControl.OnControlDoubleTapped`, `OpenFolderWindow`. | `AttachFrameDrag`, `BringFrameToFront`, `ZIndex`, `PointerPressed`, `DoubleTapped`, `RouteFinished`, `FrameControl`, `OpenFolderWindow`, `FrameHeader` | Major |
| `UX-14` | В«РР· РѕРєРЅР° вЂњРќРµСЂР°Р·РјРµС‰С‘РЅРЅС‹РµвЂќ РєР°СЂС‚РѕС‡РєСѓ РЅРµР»СЊР·СЏ РїРµСЂРµРЅРµСЃС‚Рё СЃСЂР°Р·Сѓ РІ РїР°РїРєСѓ: РѕРЅР° РїР°РґР°РµС‚ РЅР° РґРѕСЃРєСѓ РїРѕРІРµСЂС… РїР°РїРєРё, Рё РµС‘ РїСЂРёС…РѕРґРёС‚СЃСЏ РїРµСЂРµРЅРѕСЃРёС‚СЊ РІ РїР°РїРєСѓ РїРѕРІС‚РѕСЂРЅРѕ.В» | Pending/inbox placement always materialized card on board and never checked folder hit target at drop point. | `MainWindow` РїРѕ РѕС‚РїСѓСЃРєР°РЅРёСЋ РІС‹Р·С‹РІР°РµС‚ `BoardCanvas.PlacePendingItem`, РєРѕС‚РѕСЂС‹Р№ С‚РѕР»СЊРєРѕ СЃС‚Р°РІРёР» РєР°СЂС‚РѕС‡РєСѓ РЅР° С…РѕР»СЃС‚ (`AddCard`). РќРµС‚ РїСЂРѕРІРµСЂРєРё `FindFolderAt`/СЃРѕС…СЂР°РЅРµРЅРёСЏ РІ РїР°РїРєСѓ РґР»СЏ pending-СЌР»РµРјРµРЅС‚Р°. | `PlacePendingItem`, `PendingPlacement`, `GetPendingPlacementItems`, `FindFolderAt`, `StoreItemInFolder`, `Inbox`, `РќРµСЂР°Р·РјРµС‰С‘РЅРЅС‹Рµ` | Major |
| `UX-15` | «ПКМ по пустому месту доски не срабатывает далеко от карточек (примерно >1000–1500 px): контекстное меню не появляется.» | Canvas context menu depended on a cached right-click point and/or `ContextRequested` reaching a specific huge transformed element; in distant areas the event/point could be missed. | `OnContextRequested` брал точку из `_lastContextBoardPoint` вместо `e.TryGetPosition(this)`; обработчик висел только на `CanvasRoot`. Вычислять `boardPoint` из аргументов события, игнорировать `CardControl/FrameControl`, добавить фолбэк-обработку `ContextRequested` на уровне `BoardCanvas`. | `BoardCanvas`, `OnContextRequested`, `ContextRequested`, `TryGetPosition`, `ScreenToBoard`, `_lastContextBoardPoint`, `CanvasRoot` | Major |

### 3.1. Правило проверки drag-and-drop

При любом баге перетаскивания проверяй три вещи:

1. **Координатное пространство**: `Canvas.Left/Top` против `RenderTransform` против зума.
2. **Состояние захвата**: `PointerCapture`, `PointerCaptureLost`, `e.Handled`.
3. **Побочные эффекты**: `SetCardsPerfMode`, `UpdateLinks`, `InvalidateVisual`, автосохранение.

---

## 4. LOGIC — логика и состояние

Баги, когда код «работает», но данные, состояние или UI расходятся.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `LOGIC-01` | «Данные изменились, а UI показывает старое значение.» | Missing `INotifyPropertyChanged` or collection notification. | Свойство без `SetProperty`; класс не наследует `ObservableObject`; коллекция заменена, а не изменена; `Binding Mode=OneTime`; `DataContext` устарел; `PropertyChanged` не вызван. | `ObservableObject`, `SetProperty`, `OnPropertyChanged`, `ObservableCollection`, `Mode=OneTime`, `DataContext` | Critical |
| `LOGIC-02` | «Сохранилось старое или неверное значение.» | Stale view model; model sync missing before save. | Диалог редактирует копию; `Save` не вызван; модель не обновлена; debounce не сработал; окно закрыто без commit. | `Save`, `ToModel`, `Apply`, `CardItemVm`, `BoardService.Save` | Critical |
| `LOGIC-03` | «Удаляется не та карточка или удаляется лишнее.» | Selection/id mismatch; stale index; closure capture. | `SelectedCard` не совпадает с `Model.Id`; удаление по индексу после сортировки; `FirstOrDefault` без проверки; multi-select; замыкание захватило старую переменную. | `Delete`, `Remove`, `SelectedCard`, `Id`, `FirstOrDefault`, `RemoveAll` | Critical |
| `LOGIC-04` | «Карточки дублируются после загрузки или переключения доски.» | Load appends without clearing; duplicate event subscriptions. | `Children.Clear()` не вызван; `LoadBoard` вызван дважды; `DataContextChanged`; переключение без сброса слоёв; `Items` и `Children` синхронизируются дважды. | `Children.Clear`, `LoadBoard`, `Reload`, `DataContextChanged`, `_cardsLayer` | Major |
| `LOGIC-05` | «После удаления карточки осталась связь в пустоту.» | Orphan `CardLink`. | Ссылки не фильтруются по существующим id; удаление не чистит `Board.Links`; сохраняются старые связи; `LinksLayer` рисует по id. | `CardLink`, `Links`, `RemoveAll`, `Where`, `Orphan` | Major |
| `LOGIC-06` | «Позиция или размер карточки не сохраняются после перезапуска.» | Visual position not written back to the model. | Обновляется только `Canvas.Left/Top`; `PointerReleased` не сохраняет; `Model.X/Y` не синхронизированы; `Save` пропущен; округление. | `Canvas.GetLeft`, `Model.X`, `PointerReleased`, `Save`, `W`, `H` | Major |
| `LOGIC-07` | «Фильтр или поиск не сбрасывается, карточки остаются скрытыми.» | Filter state persists; search hit not cleared. | `BoardFilterState` живёт дольше доски; `IsSearchHit` не сброшен; `IsVisible` не восстановлен; поиск по старому запросу. | `BoardFilterState`, `IsSearchHit`, `Filter`, `Search`, `IsVisible` | Minor |
| `LOGIC-08` | «Undo/Redo восстанавливает не то состояние.» | Command stack stores mutable references instead of snapshots. | В стеке ссылки на мутируемые модели; нет deep clone; стек не очищается при смене доски; действие не попадает в стек. | `Undo`, `Redo`, `Stack`, `Command`, `Clone`, `Snapshot` | Major |
| `LOGIC-09` | «Смена темы или языка применилась не ко всем окнам.» | Theme/language applied only to the main window; open windows keep old resources. | `ThemeService.Apply` вызван только для `MainWindow`; `Loc` статичен; нет события `LanguageChanged`; открытые диалоги не перерисованы; `MessageBox` уже создан. | `ThemeService.Apply`, `Loc`, `LanguageChanged`, `Application.Current.Resources`, `Window` | Major |
| `LOGIC-10` | «Чек-лист: галочка не меняет статус или прогресс карточки.» | Checklist item model not notifying; status computed once. | `ChecklistPreviewItem` — `record` без уведомлений; `Done` не сохраняется; прогресс не пересчитывается; статус карточки не обновляется. | `Checklist`, `Done`, `Progress`, `Status`, `record` | Major |
| `LOGIC-11` | «Переключение доски теряет несохранённые изменения.» | Auto-save missing on board switch. | `Save` только при закрытии; переключение сразу грузит другую доску; `IsDirty` игнорируется; autosave-таймер не успел. | `SwitchBoard`, `Save`, `Dirty`, `IsDirty`, `LoadBoard`, `BoardAutosaveSeconds` | Critical |

### 4.1. Правило MVVM-проверки

Если UI не обновился, проверяй по порядку:

1. `DataContext` — тот ли объект.
2. `Binding` — тот ли путь и режим.
3. `INotifyPropertyChanged` — вызывается ли `SetProperty`.
4. Коллекция — `ObservableCollection` или обычный `List`.
5. Поток — не фоновая ли операция.
6. `x:DataType` — совпадает ли тип с реальным `DataContext`.
| `LOGIC-12` | В«Р’ РЅР°СЃС‚СЂРѕР№РєР°С… РІС‹Р±СЂР°РЅ С†РІРµС‚ СЃРІСЏР·РµР№, РЅРѕ РЅР° РґРѕСЃРєРµ Р»РёРЅРёРё РѕСЃС‚Р°СЋС‚СЃСЏ СЃС‚Р°СЂРѕРіРѕ С†РІРµС‚Р° (РёР»Рё С†РІРµС‚Р° С‚РµРјС‹); РёР·РјРµРЅРµРЅРёРµ РЅРµ РїСЂРёРјРµРЅСЏРµС‚СЃСЏ СЃСЂР°Р·Сѓ.В» | Link rendering ignored persisted `AppSettings.LinkColor` and/or had no live preview path; board used theme accent as source. | `BoardCanvas.UpdateLinks/GetAccentHex` РЅРµ С‡РёС‚Р°Р»Рё `Settings.LinkColor`; РїРѕСЃР»Рµ СЃРѕС…СЂР°РЅРµРЅРёСЏ РЅРµ Р±С‹Р»Рѕ РѕР±РЅРѕРІР»РµРЅРёСЏ Р»РёРЅРёР№. РќСѓР¶РЅС‹: РёСЃС‚РѕС‡РЅРёРє С†РІРµС‚Р° РёР· РЅР°СЃС‚СЂРѕРµРє, `SetLinkColorPreview`/СЃРѕР±С‹С‚РёРµ РёР· `SettingsWindow`, РѕР±РЅРѕРІР»РµРЅРёРµ РїСЂРё СЃРѕС…СЂР°РЅРµРЅРёРё/РѕС‚РјРµРЅРµ. | `AppSettings.LinkColor`, `LinkColorPicker`, `UpdateLinks`, `GetConfiguredLinkColorHex`, `SetLinkColorPreview`, `LinksLayer`, `SettingsWindow.LinkColorChanged` | Major |

## 5. PERF — производительность

Фризы, долгая загрузка, высокий CPU/GPU, рост памяти, layout thrashing.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `PERF-01` | «Фризы и рывки при перетаскивании карточек, особенно когда их много.» | Per-pointer-move layout invalidation plus acrylic recomposition and LINQ work. | `Canvas.SetLeft` каждый кадр; все карточки в perf mode; `UpdateLinks` на каждый `PointerMoved`; нет throttle; `InvalidateVisual` у слоя связей; LINQ в горячем пути. | `PointerMoved`, `Canvas.SetLeft`, `SetCardsPerfMode`, `UpdateLinks`, `InvalidateVisual`, `Stopwatch` | Critical |
| `PERF-02` | «Долго загружается доска или приложение стартует несколько секунд.» | Synchronous I/O and image decode on the UI thread. | `File.ReadAllText` в конструкторе; большой JSON; `new Bitmap(path)`; много карточек; нет `Task.Run`/`async`. | `ReadAllText`, `Load`, `Task.Run`, `async`, `Bitmap`, `JsonSerializer.Deserialize` | Major |
| `PERF-03` | «Память растёт, приложение со временем начинает тормозить.» | Event handler, timer and bitmap leaks. | `ThemeChanged +=` без `-=`; `DispatcherTimer` не остановлен; `Bitmap` не `Dispose`; статические события; кэш изображений без лимита. | `+=`, `-=`, `ThemeChanged`, `DispatcherTimer`, `Dispose`, `Bitmap` | Major |
| `PERF-04` | «Layout дёргается, элементы прыгают при изменении размера окна.» | Layout thrashing / measure loops. | Привязка к `ActualWidth`; бесконечный `Canvas`; `Grid` со `Star`; `TextBlock` с переносом; изменение `Width/Height` внутри `MeasureOverride`. | `MeasureOverride`, `ArrangeOverride`, `ActualWidth`, `Width`, `Height`, `InvalidateMeasure` | Major |
| `PERF-05` | «Стекло тормозит, GPU или CPU загружены даже без действий.» | Acrylic surfaces per card plus blur composition cost. | `AcrylicInteractiveSurface` на каждой карточке; большой `BlurRadius`; много слоёв; perf mode не включается; прозрачное окно. | `AcrylicInteractiveSurface`, `Blur`, `Material`, `SetPerfMode`, `Glass` | Major |
| `PERF-06` | «При простое постоянно грузится CPU, вентилятор шумит.» | Animation timer or invalidate loop running continuously. | `LinksLayer` таймер запущен и не остановлен; glow-анимация; `InvalidateVisual` каждые 60 мс; прогресс-анимация. | `DispatcherTimer`, `Interval`, `Tick`, `InvalidateVisual`, `Start`, `Stop` | Major |
| `PERF-07` | «Много карточек — всё виснет, окно не отвечает.» | No virtualization in `Canvas`; full visual tree per card. | `Canvas` не виртуализирует; 1000+ `CardControl`; acrylic у каждой; связи пересчитываются; LINQ по всем элементам. | `Canvas`, `ItemsControl`, `VirtualizingStackPanel`, `Children.Add`, `CardControl` | Major |
| `PERF-08` | «Сохранение фризит UI, особенно на сетевом диске или в OneDrive.» | Synchronous disk writes on every change. | `Save` на каждое нажатие; `AtomicFile` синхронно; нет debounce; запись на сетевой диск. | `Save`, `File.WriteAllText`, `AtomicFile`, `Debounce`, `Timer` | Major |
| `PERF-09` | «Изображения грузятся долго и едят память.» | Full-resolution decode; no `DecodePixelWidth`. | `new Bitmap(path)` без downsample; нет кэша; большие PNG; `MemoryStream` не освобождён. | `Bitmap`, `DecodePixelWidth`, `ImageService`, `MemoryStream` | Minor |

### 5.1. Как измерять

- Для drag: `Stopwatch` вокруг `PointerMoved` и `UpdateLinks`, вывод в `Debug`.
- Для загрузки: время `LoadBoard` и `JsonSerializer.Deserialize`.
- Для памяти: `GC.GetTotalMemory(false)` до и после открытия доски.
- Для CPU простоя: `dotnet-counters` или диспетчер задач при открытом окне без действий.
- Для GPU: диспетчер задач → вкладка «Производительность» → GPU.

---

## 6. CRASH — падения и исключения

Приложение упало, вылетело, процесс исчез, белый экран, окно не открылось.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `CRASH-01` | «Приложение падает при старте с `MissingMethodException` или `TypeLoadException`.» | Binary incompatibility between a NuGet package and the Avalonia version. | `IconPacks.Avalonia` собран под Avalonia 11; сигнатура `DynamicResourceExtension.ProvideValue(IServiceProvider)` изменилась в Avalonia 12; пакет с нативными зависимостями. | `MissingMethodException`, `TypeLoadException`, `IconPacks`, `Avalonia`, `ProvideValue`, `startup-error.log` | Critical |
| `CRASH-02` | «`XamlParseException`: окно не открывается, белый экран.» | XAML loader failure: unknown type, property or resource. | Опечатка в `.axaml`; отсутствует `xmlns`; `StaticResource` не найден; несовпадение `x:DataType`; ошибка compiled binding. | `AvaloniaXamlLoader`, `XamlParseException`, `StaticResource`, `xmlns`, `x:DataType` | Critical |
| `CRASH-03` | «`NullReferenceException` при открытии окна или диалога.» | `FindControl` returns null before the template is applied. | Имя не совпадает; контрол внутри `DataTemplate`; `InitializeComponent` не вызван или вызван позже; `null!` без проверки. | `FindControl`, `null!`, `InitializeComponent`, `Name=`, `OnApplyTemplate` | Critical |
| `CRASH-04` | «Процесс стартует и сразу исчезает, окно не появляется.» | Unhandled exception before window creation; no console output. | Отсутствует зависимость; падение в `Program.Main`; битый `settings.json`; нативная DLL; `AppDomain.UnhandledException` не перехвачен. | `startup-error.log`, `AppDomain.UnhandledException`, `try/catch`, `Program.cs` | Critical |
| `CRASH-05` | «Приложение зависает намертво или падает с `StackOverflowException`.» | Recursive layout, binding or event loop. | Сеттер свойства вызывает себя; `MeasureOverride` инвалидирует measure; цикл `DataContextChanged`; рекурсивный `UpdateLinks`. | `StackOverflow`, `MeasureOverride`, `InvalidateMeasure`, `setter`, `PropertyChanged` | Critical |
| `CRASH-06` | «`IOException` или `UnauthorizedAccessException` при сохранении.» | File locked, path invalid or permissions missing. | Два экземпляра приложения; антивирус или OneDrive; `.tmp`; нет прав; файл открыт в другом процессе. | `IOException`, `UnauthorizedAccessException`, `File.Move`, `AtomicFile`, `.tmp` | Critical |
| `CRASH-07` | «Нет доступа к workspace, приложение не может создать папку.» | Workspace permissions or read-only path. | ACL `%APPDATA%`; portable-режим на защищённом диске; атрибут read-only; групповая политика. | `UnauthorizedAccessException`, `WorkspacePath`, `Directory.CreateDirectory` | Major |
| `CRASH-08` | «`OutOfMemoryException` при больших изображениях или досках.» | Bitmap/LOH pressure. | Огромные PNG; тысячи карточек; `Bitmap` не освобождён; утечка изображений. | `OutOfMemoryException`, `Bitmap`, `GC`, `Dispose` | Major |
| `CRASH-09` | «Падение композиции или Acrylic на некоторых GPU, в RDP.» | Composition/ANGLE/D3D issue. | `AcrylicBlur` не поддержан; удалённый рабочий стол; старый драйвер; прозрачность окна. | `AcrylicBlur`, `Composition`, `TransparencyLevelHint`, `GPU`, `render` | Major |

### 6.1. Первое действие при падении

1. Открой `S:\CheckLore\CheckLore.App\bin\Debug\net9.0\startup-error.log`.
2. Если файла нет — запусти из консоли:
   ```powershell
   cd S:\CheckLore\CheckLore.App\bin\Debug\net9.0
   .\CheckLore.App.exe
   ```
3. Проверь `Windows Event Viewer` → `Windows Logs` → `Application` → `.NET Runtime`.
4. Включи подробный лог: `AppDomain.CurrentDomain.UnhandledException` и `TaskScheduler.UnobservedTaskException` в `Program.cs`.
5. Для XAML — запусти с `AVALONIA_XAML_DEBUG=1` или через DevTools.

## 7. DATA — хранение и JSON

Проблемы с `settings.json`, `state.json`, досками, томами, `board_log.txt`, изображениями, кодировкой и совместимостью с Electron.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `DATA-01` | «JSON читается с ошибкой или в тексте кракозябры вместо русских букв.» | Encoding/BOM mismatch. | UTF-8 BOM; запись в ANSI; `JavaScriptEncoder`; `File.ReadAllText` без `Encoding.UTF8`; ручное редактирование файла. | `Encoding.UTF8`, `BOM`, `WriteAllText`, `JsonSerializer`, `UnsafeRelaxedJsonEscaping` | Critical |
| `DATA-02` | «Пропали тома или заметки, список пустой.» | Tomes directory mismatch, extension filter or title/filename confusion. | `TomesDir` указывает не туда; `.md` против `.json`; формат Electron; backup не восстановлен; фильтр `EnumerateFiles`. | `TomeService`, `TomesDir`, `.md`, `.json`, `EnumerateFiles` | Critical |
| `DATA-03` | «`board_log.txt` не пишется или растёт бесконечно.» | Logging path, permissions or rotation. | Относительный путь; нет `Flush`; нет ротации; файл занят другим процессом. | `board_log`, `AppendAllText`, `Log`, `FileStream`, `Flush` | Minor |
| `DATA-04` | «Остаются файлы `.tmp` или данные теряются при записи.» | Atomic write not completed. | `File.Replace` или `File.Move` упал; `.tmp` не удалён; антивирус; два процесса одновременно. | `AtomicFile`, `.tmp`, `File.Move`, `File.Replace` | Major |
| `DATA-05` | «Electron и C# видят разные данные, доски не совпадают.» | Workspace path or JSON format mismatch. | `%APPDATA%\CheckLore\CheckLoreWorkspace` против другого пути; имена JSON-свойств; default-значения; версия формата. | `WorkspaceService`, `ResolveWorkspacePath`, `APPDATA`, `CheckLoreWorkspace`, `JsonPropertyName` | Critical |
| `DATA-06` | «Настройки не сохраняются или сбрасываются после перезапуска.» | Settings write/read failure or defaults overwrite. | `Save` не вызван при выходе; `ShutdownMode`; `JsonException` → defaults; неверный путь; конкурентная запись. | `SettingsService`, `settings.json`, `Save`, `Load`, `AppSettings` | Major |
| `DATA-07` | «Открывается не та доска или окно за пределами экрана.» | Stale `state.json`. | `LastBoardId` указывает на удалённую доску; `WindowState` вне экрана; state не сохранён при закрытии. | `StateService`, `state.json`, `LastBoardId`, `WindowState`, `Restore` | Minor |
| `DATA-08` | «Картинки не отображаются после переноса workspace.» | Absolute paths or missing `images` directory. | Абсолютный путь в JSON; папка `images` не скопирована; относительный путь разрешается от другого корня. | `ImageService`, `ImagesDir`, `Src`, `Path.Combine`, `absolute` | Major |
| `DATA-09` | «Бэкапы томов не создаются.» | Backup rotation or copy failure. | `BackupsDir` отсутствует; `Copy` упал; бэкап только при сохранении; лимит хранения. | `BackupsDir`, `backup`, `Copy`, `TomeService` | Minor |
| `DATA-10` | «Битый JSON → пустая доска или падение при загрузке.» | No `try/catch` on deserialize. | Частичная запись; ручная правка; несовместимая версия; нет fallback и бэкапа. | `JsonSerializer.Deserialize`, `try/catch`, `JsonException`, `backup` | Critical |
| `DATA-11` | «Кириллица в имени файла или пути ломается.» | Encoding, path normalization or long path. | ANSI; недопустимые символы; путь длиннее 260; нормализация Unicode. | `Path`, `Encoding`, `GetInvalidFileNameChars`, `260`, `Normalize` | Major |

### 7.1. Формат workspace

```
%APPDATA%\CheckLore\CheckLoreWorkspace\
├── boards\            # JSON-доски
├── tomes\             # тома (Markdown/JSON)
│   └── backups\       # резервные копии томов
├── images\            # вложения
├── settings.json      # настройки, UTF-8 без BOM
└── state.json         # последняя доска, размеры окон
```

### 7.2. Правила безопасной записи

1. Читать через `File.ReadAllText(path, Encoding.UTF8)`.
2. Писать через `AtomicFile` (временный файл → `File.Replace`/`File.Move`).
3. Всегда иметь резервную копию перед перезаписью.
4. Не писать `null` вместо пустых коллекций.
5. Сериализовать с `WriteIndented = true` и `UnsafeRelaxedJsonEscaping`, чтобы кириллица оставалась читаемой.
6. Проверять `JsonException` и показывать пользователю понятное сообщение, а не падать.

## 8. AVA — специфика Avalonia

Баги, связанные именно с Avalonia: `x:DataType`, `CompiledBindings`, `ItemsControl`, `Canvas`, `TransparencyLevelHint`, стили, ресурсы, потоки.

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `AVA-001` | «Карточки (`CardControl`) добавляются в `Canvas`, но не отображаются на экране. В логах и коллекции они есть, визуально их нет.» | `CardControl` is instantiated and added to `Canvas.Children`, but is not rendered or not visible. | `Canvas.Left/Top` = `NaN` или не заданы; нулевые `Width/Height`; неверный слой; `IsVisible=false`; `Opacity=0`; `ZIndex`; `ClipToBounds`; `DataContext`/`x:DataType`; `InitializeComponent`; фоновый поток. Полный разбор — в разделе 8.1. | `Children.Add`, `CardControl`, `Canvas.SetLeft`, `Canvas.SetTop`, `_cardsLayer`, `Bounds`, `IsVisible`, `Opacity`, `ZIndex`, `ClipToBounds`, `DataContext`, `x:DataType`, `InitializeComponent` | Critical |
| `AVA-002` | «Привязки пустые, в логах AVLN, поля не заполняются.» | `x:DataType` / compiled binding type mismatch. | Неверный тип в `x:DataType`; переименовано свойство; `x:DataType` на `UserControl` вместо типа элемента; отсутствует `using`; `AvaloniaUseCompiledBindingsByDefault`. | `x:DataType`, `CompiledBindings`, `AvaloniaUseCompiledBindingsByDefault`, `Binding`, `AVLN` | Critical |
| `AVA-003` | «`Canvas.Left`/`Top` не применяются, элемент стоит в углу.» | Attached property set on the wrong element or parent is not a `Canvas`. | Свойство выставлено не тому элементу; родитель не `Canvas`; `NaN`; `LayoutTransform`; привязка перезаписывает значение. | `Canvas.SetLeft`, `Canvas.GetLeft`, `AttachedProperty`, `Canvas` | Major |
| `AVA-004` | «`ItemsControl` не показывает элементы, список пустой.» | Missing `ItemsSource`, `ItemTemplate` or wrong `ItemsPanel`. | Нет `ItemsSource`; нет `ItemTemplate`; неверный `ItemsPanel`; `DataContext` не тот; коллекция не `ObservableCollection`. | `ItemsControl`, `ItemsSource`, `ItemTemplate`, `ItemsPanel`, `DataContext` | Major |
| `AVA-005` | «`TransparencyLevelHint` не работает: окно чёрное или непрозрачное.» | Transparency level unsupported or overridden by background. | Платформа не поддерживает; `AcrylicBlur`; непрозрачный `Background`; RDP; Linux/macOS. | `TransparencyLevelHint`, `AcrylicBlur`, `WindowTransparencyLevel`, `Background` | Major |
| `AVA-006` | «`AcrylicInteractiveSurface` не рендерится, панель пустая.» | Acrylic surface has zero size, is covered or composition unavailable. | Нулевой размер; за непрозрачным `Border`; `Material=null`; композиция недоступна; `ClipToBounds`. | `AcrylicInteractiveSurface`, `Material`, `Bounds`, `Background`, `ClipToBounds` | Major |
| `AVA-007` | «Стиль или селектор не применяется к контролу.» | Style selector not matching; local value wins. | `Classes` не задан; опечатка в селекторе; локальное значение важнее стиля; словарь темы не загружен. | `Classes`, `Selector`, `Style`, `DynamicResource`, `Theme` | Minor |
| `AVA-008` | «`FindControl` возвращает `null`, окно падает.» | Named control not found before template applied. | Имя не совпадает; шаблон не применён; контрол внутри `DataTemplate`; порядок `InitializeComponent`. | `FindControl`, `Name`, `TemplateApplied`, `OnApplyTemplate` | Major |
| `AVA-009` | «Изменение UI из фонового потока, случайные падения.» | UI thread violation. | `Task.Run`; `async void`; таймер; изменение `ObservableCollection` из другого потока. | `Dispatcher.UIThread`, `CheckAccess`, `Invoke`, `Post`, `Task.Run` | Critical |
| `AVA-010` | «`StaticResource`/`DynamicResource` не найден, XAML падает.» | Resource key missing or dictionary not merged. | Словарь не подключён; опечатка ключа; тема не загружена; `StaticResource` ищет только вверх по дереву. | `StaticResource`, `DynamicResource`, `ResourceDictionary`, `MergedDictionaries`, `Key` | Major |
| `AVA-011` | «Рамка или декорации окна ведут себя не так.» | Window decorations / extended client area. | `SystemDecorations`; `WindowDecorations`; `ExtendClientArea`; кастомный title bar; resize border. | `SystemDecorations`, `WindowDecorations`, `ExtendClientAreaToDecorationsHint`, `CanResize` | Major |
| `AVA-012` | «`Interaction.Behaviors` не резолвится в XAML.» | Declarative behaviors unavailable or package incompatible. | Нет `xmlns`; Avalonia 12 несовместим с декларативным синтаксисом; пакет собран под старую версию. | `Interaction.Behaviors`, `Xaml.Behaviors`, `xmlns`, `Behaviors` | Minor |
| `AVA-013` | «В логе много ошибок Binding, но приложение работает.» | Binding path/type/converter errors. | Опечатка `Path`; `null`; несовпадение типов; нет конвертера; `Mode=TwoWay` без сеттера. | `Binding`, `Path`, `Converter`, `Avalonia.Data`, `log` | Minor |
| `AVA-014` | «`RenderTransform` обрезает элемент или смещает hit test.» | Transform does not affect layout; clipping and hit-test offset. | Трансформация не влияет на layout; координаты hit test; `ClipToBounds`; `TranslateTransform`; `ScaleTransform`. | `RenderTransform`, `LayoutTransform`, `ClipToBounds`, `TranslateTransform`, `ScaleTransform` | Major |

### 8.1. AVA-001 — подробный разбор: карточки в Canvas не видны

**Симптом.** В `Board.Items` карточки есть, в `_cardsLayer.Children` они тоже есть, но на экране пусто. Иногда карточку можно найти мышью или она появляется после изменения размера окна.

**Это не один баг, а класс состояний.** Проверяй по порядку.

#### 1. Геометрия

- `Canvas.GetLeft(control)` и `Canvas.GetTop(control)` возвращают `NaN` или неверные значения.
- `control.Bounds` имеет `Width=0` или `Height=0`.
- Координаты выходят за `Board.Width/Height` или за видимую область `ScrollViewer`.
- `RenderTransform` (зум, панорама) уводит карточку за пределы viewport.

#### 2. Видимость

- `IsVisible=false` после фильтра, поиска или сворачивания рамки (`IsHiddenByCollapsedFrame`).
- `Opacity=0` после perf mode или анимации.
- `CardRoot.Background=null`, а `CardGlass` не отрисовался → карточка «прозрачная», но hit test есть.
- `CardControl` добавлен в `FramesLayer` вместо `_cardsLayer`.
- `_cardsLayer` имеет нулевой размер или `IsVisible=false`.

#### 3. Порядок слоёв

В `BoardCanvas.axaml` порядок должен быть:

```xml
<Canvas Name="CanvasRoot">
  <Canvas Name="FramesLayer"/>
  <views:LinksLayer Name="LinksLayerEl"/>
  <Canvas Name="CardsLayer"/>
</Canvas>
```

Если `FramesLayer` окажется после `CardsLayer`, непрозрачная рамка закроет карточки. Проверь `ZIndex`.

#### 4. Данные и шаблон

- `DataContext` не установлен → `CardControl` отрисует пустой шаблон.
- `x:DataType` не совпадает с `CardItemVm` → compiled binding молча не сработает.
- `InitializeComponent()` упал, а исключение проглочено в `try/catch` → контрол без визуального дерева.
- `ItemsControl` и ручное добавление в `Children` конфликтуют: элементы либо дублируются, либо не отображаются.

#### 5. Поток и жизненный цикл

- `CardControl` создан и добавлен из фонового потока → исключение или отсутствие рендера.
- `Children.Add` вызван до того, как `BoardCanvas` попал в визуальное дерево.
- `Measure`/`Arrange` не произошли после добавления: попробуй `InvalidateMeasure()` и `InvalidateVisual()`.
- Контрол удалён из дерева, но остался в `_cardsLayer.Children`.

#### 6. Что смотреть в коде

```csharp
var control = new CardControl { DataContext = vm };
Canvas.SetLeft(control, model.X);
Canvas.SetTop(control, model.Y);
_cardsLayer.Children.Add(control);
```

Проверь:

- `model.X/Y` не `NaN` и не `double.NaN`;
- `model.W/H` больше нуля;
- `_cardsLayer` — именно `CardsLayer`, а не `FramesLayer`;
- `vm` не `null`;
- `CardControl.InitializeComponent()` вызван;
- `CardControl` не находится под `ClipToBounds=true`;
- `ZIndex` карточки не отрицательный;
- `IsVisible` и `Opacity` не сброшены.

#### 7. Быстрый диагностический чек-лист

| Проверка | Ожидание |
|---|---|
| `_cardsLayer.Children.Count` | Растёт после загрузки |
| `control.Bounds` | `Width > 0`, `Height > 0` |
| `Canvas.GetLeft(control)` | Число, не `NaN` |
| `control.IsVisible` | `true` |
| `control.Opacity` | `1.0` |
| `control.DataContext` | `CardItemVm`, не `null` |
| `control.Parent` | `CardsLayer` |
| `control.VisualRoot` | Не `null` |
| `CardsLayer.IsVisible` | `true` |
| `FramesLayer.ZIndex` | Меньше, чем у `CardsLayer` |

## 9. Карта сущностей CheckLore

### 9.1. Кто за что отвечает

| Сущность | Файлы | Ключевые классы | Ответственность | Типичные ID |
|---|---|---|---|---|
| Workspace и хранение | `CheckLore.Core\Services\WorkspaceService.cs`, `AtomicFile.cs`, `SettingsService.cs`, `StateService.cs` | `WorkspaceService`, `AtomicFile`, `SettingsService`, `StateService` | Пути, `settings.json`, `state.json`, атомарная запись | `DATA-01`, `DATA-04`, `DATA-05`, `DATA-06` |
| Доски | `CheckLore.Core\Services\BoardService.cs`, `BoardTemplates.cs` | `BoardService`, `BoardTemplates` | Загрузка/сохранение досок, шаблоны, список досок | `DATA-02`, `DATA-10`, `LOGIC-11` |
| Модель доски | `CheckLore.Core\Models\Board.cs`, `CardItem.cs`, `CardLink.cs`, `StatusDefinition.cs`, `Attachment.cs` | `Board`, `CardItem`, `CardLink`, `FrameColor`, `StatusDefinition`, `Attachment` | JSON-формат, `Normalize()`, `Clone()` | `CARD-*`, `FRAME-*`, `LINK-*`, `DATA-01` |
| Холст доски | `CheckLore.App\Views\BoardCanvas.axaml`, `BoardCanvas.axaml.cs`, `BoardGrid.cs` | `BoardCanvas`, `BoardGrid`, `BoardFilterState` | Слои, drag, resize, snap, выделение, фильтр, контекстные меню | `UX-01`…`UX-10`, `PERF-01`, `AVA-001` |
| Карточка | `CheckLore.App\Views\CardControl.axaml`, `.axaml.cs`, `CardEditDialog.*` | `CardControl`, `CardItemVm`, `CardEditDialog` | Визуал карточки, стекло, ресайз, редактирование | `VIS-02`, `VIS-04`, `UX-03`, `CARD-*` |
| Рамка | `CheckLore.App\Views\FrameControl.axaml`, `.axaml.cs` | `FrameControl`, `CardItem` с `Type="frame"`, `FrameColor` | Перемещение, ресайз, сворачивание, цвет, z-order | `VIS-05`, `FRAME-*` |
| Связи | `CheckLore.App\Views\LinksLayer.cs` | `LinksLayer`, `CardLink` | Рисование линий, анимация, привязка к карточкам | `VIS-05`, `LINK-*` |
| Тома | `CheckLore.App\Views\TomeWindow.*`, `TomeManagerWindow.*`, `TomeSearchDialog.*`, `TomeTypeDialog.*`, `CheckLore.Core\Services\TomeService.cs` | `TomeWindow`, `TomeManagerWindow`, `TomeSearchDialog`, `TomeService`, `Tome` | Редактор, Markdown, чек-лист, поиск, автосохранение, бэкапы | `TOME-*`, `DATA-02`, `DATA-09` |
| Оболочка | `MainWindow.axaml`, `.axaml.cs`, `MainWindowViewModel.cs`, `BoardRowVm.cs` | `MainWindow`, `MainWindowViewModel`, `BoardRowVm` | Тулбар, меню, навигация по доскам, горячие клавиши | `UX-07`, `UX-12`, `LOGIC-09` |
| Темы и стекло | `Services\ThemeService.cs`, `Styles\GlassResources.axaml`, `AppStyles.axaml`, `Icons.axaml` | `ThemeService`, `ThemePalette` | 11 тем, `GlassOpacity`, light/dark, иконки | `VIS-01`…`VIS-13`, `LOGIC-09` |
| Диалоги | `Views\MessageBoxHelper.cs`, `ConfirmDialog`, `InfoDialog`, `RenamePromptDialog`, `CreateBoardDialog`, `BrowseBoardsDialog`, `SettingsWindow` | `MessageBoxHelper`, `ConfirmDialog`, `InfoDialog`, `SettingsWindow` | Подтверждения, настройки, выбор доски | `VIS-08`, `VIS-09`, `UX-11` |
| Локализация | `Services\Loc.cs` | `Loc` | Словари RU/EN, переключение языка | `LOGIC-09` |
| Запуск и tray | `Program.cs`, `App.axaml.cs`, `Services\AutostartService.cs` | `Program`, `App`, `AutostartService` | Старт, crash log, tray, автозапуск, закрытие в tray | `CRASH-01`, `CRASH-04`, `DATA-06` |
| Звук | `Services\SoundService.cs` | `SoundService` | Звуковые эффекты | `PERF-06` |

### 9.2. CARD — баги карточки

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `CARD-01` | «Карточка сохраняется без текста или заголовка.» | View model changes not copied back to `CardItem` before save. | `CardEditDialog` редактирует копию; `ToModel`/`Apply` не вызван; `Title`/`Content` остаются `null`; `Save` вызван до commit. | `CardEditDialog`, `ToModel`, `Apply`, `Title`, `Content`, `Save` | Critical |
| `CARD-02` | «Тип карточки теряется или меняется: заметка становится обычной, изображение — заметкой.» | `CardItem.Type` not preserved through edit/clone. | `Type` перезаписан дефолтом `note`; `Clone()` не копирует `Type`; неизвестный тип из Electron; `IsFrame` вычисляется по `Type`. | `Type`, `note`, `image`, `frame`, `IsFrame`, `Clone` | Critical |
| `CARD-03` | «Метки или вложения пропадают после сохранения.» | `Labels`/`Attachments` nulled or not serialized. | `Labels=null`; `Attachments=null`; `Normalize()` не инициализирует; `JsonIgnore`; вложение не скопировано в `images`. | `Labels`, `Attachments`, `Attachment`, `Normalize`, `images` | Major |
| `CARD-04` | «Позиция, размер, прозрачность или блокировка карточки не применяются.» | Model geometry/state fields not bound or not saved. | `X/Y/W/H` не синхронизированы; `Opacity` не применён; `Locked`/`Hidden` игнорируются; `AutoSize`; `Canvas.Left/Top`. | `X`, `Y`, `W`, `H`, `Opacity`, `Locked`, `Hidden`, `AutoSize` | Major |
| `CARD-05` | «Карточка-рамка ведёт себя как обычная карточка.» | `Type="frame"` routed to the wrong control/layer. | `IsFrame` не проверен; добавлена в `CardsLayer`; `FrameControl` не создан; `FrameColor` не применён. | `IsFrame`, `frame`, `FrameControl`, `CardsLayer`, `FramesLayer` | Major |
| `CARD-06` | «Две карточки с одинаковым id, одна перезаписывает другую.» | Duplicate/empty `CardItem.Id`. | `Id` не сгенерирован; копирование без нового id; `Guid.NewGuid()` не вызван; импорт из Electron. | `Id`, `Guid.NewGuid`, `Clone`, `Duplicate` | Critical |
| `CARD-07` | «Цвет карточки или рамки ломает JSON.» | `Color` stored as `JsonElement` with wrong shape. | Ожидается строка, приходит объект; `FrameColor` вместо hex; `SetSimpleColor`/`SetFrameColor` перепутаны. | `Color`, `JsonElement`, `SimpleColorHex`, `FrameColorObj`, `SetSimpleColor`, `SetFrameColor` | Major |
| `CARD-08` | «Свёрнутая карточка не разворачивается или пропадает.» | `Collapsed` state not restored. | `Collapsed=true` не сброшен; `IsVisible` не восстановлен; `AutoSize`; состояние не сохранено. | `Collapsed`, `IsVisible`, `AutoSize`, `Restore` | Minor |

### 9.3. FRAME — баги рамки

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `FRAME-01` | «Рамка перекрывает карточки, они пропадают под ней.» | Frame layer z-order above cards or opaque frame background. | `FramesLayer` после `CardsLayer`; `ZIndex`; непрозрачный `Background` у `FrameControl`; `ClipToBounds`. | `FramesLayer`, `CardsLayer`, `ZIndex`, `Background`, `ClipToBounds` | Critical |
| `FRAME-02` | «Свёрнутая рамка скрывает не те карточки.» | `UpdateCollapsedFrameVisibility` uses wrong bounds/containment. | Сравнение `X/Y/W/H` без учёта вложенности; карточка на границе; `Collapsed` у вложенной рамки; несколько рамок. | `UpdateCollapsedFrameVisibility`, `Collapsed`, `IsHiddenByCollapsedFrame`, `Bounds` | Major |
| `FRAME-03` | «Карточки не двигаются вместе с рамкой.» | Frame drag does not move contained cards. | `AttachFrameDrag` двигает только `FrameControl`; дочерние карточки не обновлены; `Model.X/Y` не синхронизированы. | `AttachFrameDrag`, `PointerMoved`, `Model.X`, `Model.Y`, `Children` | Major |
| `FRAME-04` | «Рамку нельзя перетащить или изменить размер.» | Frame drag/resize handlers missing or blocked. | `AttachFrameDrag` не вызван; `IsHitTestVisible=false`; `PointerPressed` перехвачен; `ResizeHandle`; `Locked`. | `AttachFrameDrag`, `PointerPressed`, `ResizeHandle`, `Locked` | Major |
| `FRAME-05` | «Цвет рамки не сохраняется или сбрасывается.» | `FrameColor` serialization/apply failure. | `SetFrameColor` не вызван; `Color` перезаписан; `FrameColorObj` не применён; тема перекрашивает. | `FrameColor`, `SetFrameColor`, `FrameColorObj`, `Color`, `Background` | Minor |
| `FRAME-06` | «Рамка исчезла или стала прозрачной.» | Zero size / opacity / hidden state. | `W/H=0`; `Opacity=0`; `IsVisible=false`; `Collapsed=true`; `Hidden`; `ZIndex`. | `W`, `H`, `Opacity`, `IsVisible`, `Collapsed`, `Hidden` | Major |
| `FRAME-07` | «Удаление рамки удаляет или не удаляет карточки внутри.» | Cascade delete behavior undefined. | Удаляется только `CardItem` рамки; дочерние остаются; или наоборот удаляются все; нет подтверждения. | `Delete`, `Remove`, `Children`, `Cascade`, `Confirm` | Critical |

### 9.4. LINK — баги связей

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `LINK-01` | «Линия связи ведёт в пустоту после удаления карточки.» | Orphan `CardLink` remains in the model. | `Board.Links` не очищен; `LinksLayer.Update` получает старый список; `CardLink` ссылается на несуществующий id. | `CardLink`, `Links`, `RemoveAll`, `Update`, `Id` | Major |
| `LINK-02` | «Линия не двигается вместе с карточкой.» | Link redraw not triggered on geometry change. | `UpdateLinks` не вызван после `Canvas.SetLeft/Top`; `OnItemGeometryChanged`; `InvalidateVisual`; таймер. | `UpdateLinks`, `OnItemGeometryChanged`, `InvalidateVisual`, `Canvas.SetLeft` | Major |
| `LINK-03` | «Линия рисуется поверх карточки или под фоном.» | Z-order of `LinksLayer` and `CardsLayer`. | `LinksLayer` после `CardsLayer`; `ZIndex`; `IsHitTestVisible`; непрозрачный фон. | `LinksLayer`, `ZIndex`, `IsHitTestVisible`, `CardsLayer` | Major |
| `LINK-04` | «Связи мигают или грузят CPU.» | Animation timer runs even when there are no links. | `_animTimer` не остановлен; `InvalidateVisual` каждые 60 мс; `Update` вызывается слишком часто. | `_animTimer`, `DispatcherTimer`, `InvalidateVisual`, `Update` | Major |
| `LINK-05` | «Связь нельзя создать или она создаётся не между теми карточками.» | Hit testing / anchor selection error. | `BoardTool.Link`; `onCard`/`onFrame`; `FindAncestorOfType`; координаты; `SelectedCard`; двойной клик. | `BoardTool.Link`, `FindAncestorOfType`, `SelectedCard`, `PointerPressed` | Major |
| `LINK-06` | «Цвет связи не меняется или не сохраняется.» | `LinkColor` setting not applied. | `AppSettings.LinkColor`; `LinksLayer.Update(..., color)`; тема перекрашивает; сохранение настроек. | `LinkColor`, `LinksLayer.Update`, `settings.json` | Minor |

### 9.5. TOME — баги редактора томов

`TomeEditor` в этом проекте — это `TomeWindow` плюс `TomeService` (редактор, Markdown-предпросмотр, чек-лист, автосохранение, бэкапы, поиск).

| ID | Человеческое описание (RU) | Техническое описание (EN/C#) | Вероятные причины и что искать | Ключевые слова для поиска | Критичность |
|---|---|---|---|---|---|
| `TOME-01` | «Том не сохраняется или сохраняется не в тот файл.» | Save path/title mismatch; `TomeService` write failure. | `Title` и имя файла расходятся; `TomeService.Save` не вызван; `FilePath` пустой; `AtomicFile` упал; кодировка. | `TomeService`, `Save`, `FilePath`, `Title`, `AtomicFile` | Critical |
| `TOME-02` | «Пропал текст после переключения режима Markdown/чек-лист.» | `LoadTextIntoCurrentMode` overwrites the buffer. | `MarkdownBox.Text` и `Checklist` используют одно поле; `_loading` не выставлен; `ApplyModeUi` сбрасывает; `TextChanged` срабатывает. | `LoadTextIntoCurrentMode`, `ApplyModeUi`, `_loading`, `MarkdownBox`, `Checklist` | Critical |
| `TOME-03` | «Автосохранение не срабатывает или сохраняет слишком часто.» | `DispatcherTimer` interval/dirty flag issue. | `AutosaveTomeMinutes=0`; `_dirty` не выставлен; таймер не запущен; `Save()` в `Tick`; настройка не применена. | `_autosaveTimer`, `AutosaveTomeMinutes`, `_dirty`, `Save`, `Tick` | Major |
| `TOME-04` | «Бэкапы не создаются или создаются пустые.» | Backup timer/copy failure. | `BackupTomeMinutes=0`; `BackupsDir` отсутствует; `BackupIfNeeded` не вызван; копия до сохранения; лимит. | `_backupTimer`, `BackupTomeMinutes`, `BackupIfNeeded`, `BackupsDir` | Major |
| `TOME-05` | «Markdown-предпросмотр не обновляется или тормозит.» | Preview timer/render issue. | `_previewTimer` 220 мс; `UpdateMarkdownPreview` не вызван; `PreviewPanel.Children.Clear()`; тяжёлый рендер; исключение в `MarkdownPreview.Render`. | `_previewTimer`, `UpdateMarkdownPreview`, `PreviewPanel`, `MarkdownPreview.Render` | Major |
| `TOME-06` | «Поиск по чек-листу не находит задачи или скрывает всё.» | Filter logic in `RenderChecklistUi`. | `TaskSearchBox.Text`; `ToLowerInvariant`; `_loading`; `RenderChecklistUi` не вызван; пустой запрос; регистр. | `TaskSearchBox`, `RenderChecklistUi`, `_loading`, `ToLowerInvariant` | Major |
| `TOME-07` | «Том открывается не в том типе: Markdown вместо чек-листа.» | `tomeType` normalization/apply error. | `NormalizeTomeType`; `_tomeType`; `ApplyModeUi`; `TomeType` из JSON; настройка `TomeType`. | `NormalizeTomeType`, `_tomeType`, `ApplyModeUi`, `TomeType` | Major |
| `TOME-08` | «При закрытии теряются несохранённые изменения.» | Close without save prompt. | `Closing` не проверяет `_dirty`; автосохранение не успело; `Save` не вызван; `ShutdownMode`. | `Closing`, `_dirty`, `Save`, `ShutdownMode` | Critical |
| `TOME-09` | «Кириллица в томе превращается в кракозябры.» | Encoding/BOM mismatch. | `File.ReadAllText` без `Encoding.UTF8`; запись в ANSI; BOM; `UnsafeRelaxedJsonEscaping`. | `Encoding.UTF8`, `BOM`, `ReadAllText`, `WriteAllText` | Critical |
| `TOME-10` | «Связанные доски в томе не отображаются.» | `TomeService` link scan failure. | `LinkedBoards` пуст; `EnumerateFiles`; `IsInside`; путь; JSON-поле `tomeType`; кэш. | `LinkedBoards`, `EnumerateFiles`, `IsInside`, `TomeListItem` | Minor |

### 9.6. Связи между сущностями

```
Board
├── Items: List<CardItem>
│   ├── Type="note" | "image" | "tome" | "checklist" | "frame"
│   ├── X, Y, W, H
│   ├── Title, Content, Tag, Author, Deadline, Status
│   ├── Labels, Attachments
│   ├── Src, Url, FilePath, Preview, TomeType
│   ├── Collapsed, Color, Opacity, AutoSize, Hidden, Locked
│   └── CreatedAt, UpdatedAt
├── Links: List<CardLink>   # id → id
└── Statuses: List<StatusDefinition>
```

Правило: **любое изменение `CardItem` или `CardLink` должно проходить через слой модели и сохраняться**. Если UI меняет только визуальный контрол, данные потеряются при перезагрузке.

## 10. Диагностические сценарии

### 10.1. «Карточка есть, но её не видно» (AVA-001)

1. Проверь данные: `Board.Items` содержит карточку, `Id` не пустой.
2. Проверь слой: `_cardsLayer.Children` содержит `CardControl`, а не `FrameControl`.
3. Проверь геометрию: `Canvas.GetLeft/Top` — числа, не `NaN`; `W/H > 0`.
4. Проверь видимость: `IsVisible=true`, `Opacity=1`, `ZIndex >= 0`.
5. Проверь `Bounds` после `Measure/Arrange`: `Width > 0`, `Height > 0`.
6. Проверь `DataContext` и `x:DataType` — совпадают ли типы.
7. Проверь `ClipToBounds` у `BoardCanvas`, `CanvasRoot`, `ScrollViewer`.
8. Проверь порядок слоёв: `FramesLayer` → `LinksLayer` → `CardsLayer`.
9. Проверь, не скрыта ли карточка фильтром, поиском или свёрнутой рамкой.
10. Проверь, не добавлена ли карточка из фонового потока.

Команды:

```powershell
Select-String -Path S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs -Pattern "Children.Add|Canvas.SetLeft|Canvas.SetTop|_cardsLayer"
Select-String -Path S:\CheckLore\CheckLore.App\Views\CardControl.axaml.cs -Pattern "InitializeComponent|FindControl|DataContext"
Select-String -Path S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml -Pattern "FramesLayer|LinksLayer|CardsLayer"
```

### 10.2. «Приложение не запускается» (CRASH-01, CRASH-02, CRASH-04)

1. Открой `S:\CheckLore\CheckLore.App\bin\Debug\net9.0\startup-error.log`.
2. Запусти из консоли, чтобы увидеть вывод:
   ```powershell
   cd S:\CheckLore\CheckLore.App\bin\Debug\net9.0
   .\CheckLore.App.exe
   ```
3. Проверь Event Viewer → `Windows Logs` → `Application` → `.NET Runtime`.
4. Если `MissingMethodException` — проверь версии пакетов в `CheckLore.App.csproj`:
   - Avalonia 12.1.5;
   - `Fluid.Avalonia.Acrylic` 1.4.0;
   - `MessageBox.Avalonia` 12.1.0;
   - `Xaml.Behaviors.Avalonia` 12.1.5;
   - **не должно быть** `IconPacks.Avalonia` (собран под Avalonia 11).
5. Если `XamlParseException` — проверь `xmlns`, имена ресурсов, `x:DataType`.
6. Если процесс исчезает без лога — добавь `try/catch` в `Program.Main` и `AppDomain.UnhandledException`.
7. Пересобери:
   ```powershell
   Stop-Process -Name "CheckLore.App" -Force -ErrorAction SilentlyContinue
   dotnet build S:\CheckLore\CheckLore.sln -v q --nologo
   ```

### 10.3. «Стекло не работает или слишком тёмное» (VIS-03, VIS-04, PERF-05)

1. Проверь тему: `ThemeService.CurrentKey` должна быть `liquid-glass` для полноценного стекла.
2. Проверь `GlassOpacity` в `settings.json`: допустимо 20–100, по умолчанию 72.
3. Проверь `GlassResources.axaml`: `Glass*` ресурсы пересчитываются в `ApplyGlassResources`.
4. Проверь окно: **не должно** быть `WindowTransparencyLevel.Transparent`; фон окна непрозрачный.
5. Проверь доску: `AppBoardBg` и `BoardBg` — непрозрачные.
6. Проверь карточку: `AcrylicInteractiveSurface#CardGlass` позади `Border#CardRoot`, не наоборот.
7. Проверь светлую тему: `TintColor`/`TintOpacity` должны пересчитываться, а не оставаться тёмными.
8. Если GPU нагружен — включи perf mode при drag и уменьши `BlurRadius`.

Команды:

```powershell
Select-String -Path S:\CheckLore\CheckLore.App\Services\ThemeService.cs -Pattern "GlassOpacity|TintOpacity|TintColor|ApplyGlassResources|TransparencyLevelHint"
Select-String -Path S:\CheckLore\CheckLore.App\Views\CardControl.axaml -Pattern "CardGlass|CardRoot|AcrylicInteractiveSurface"
```

### 10.4. «Drag тормозит или темнеет всё» (UX-03, UX-04, PERF-01)

1. Найди `SetCardsPerfMode` и проверь, передаётся ли список id.
2. Проверь, что при `PointerReleased`/`PointerCaptureLost` perf mode сбрасывается.
3. Проверь, что `UpdateLinks` не вызывается на каждый `PointerMoved` без throttle.
4. Проверь, что `Canvas.SetLeft/Top` не вызывает полный `Measure` каждый кадр.
5. Проверь `SetPerfMode` у `CardControl`: он не должен менять `Opacity` у всех карточек.
6. Проверь, что faux-glass tint применяется только к активной карточке.

Команды:

```powershell
Select-String -Path S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs -Pattern "SetCardsPerfMode|PointerMoved|PointerReleased|UpdateLinks"
Select-String -Path S:\CheckLore\CheckLore.App\Views\CardControl.axaml.cs -Pattern "SetPerfMode|_perfMode|Opacity|CardGlass"
```

### 10.5. «Данные не читаются/не сохраняются» (DATA-01, DATA-05, DATA-10)

1. Проверь путь workspace: `%APPDATA%\CheckLore\CheckLoreWorkspace`.
2. Проверь кодировку файла: UTF-8 **без BOM**.
3. Проверь JSON: `JsonSerializer.Deserialize` в `try/catch`, логируй `JsonException`.
4. Проверь `AtomicFile`: временный файл → `File.Replace`/`File.Move`.
5. Проверь, что `Board.Normalize()` вызывается после загрузки.
6. Проверь, что `Items`, `Links`, `Statuses` не `null`.
7. Сделай резервную копию перед экспериментами.

Команды:

```powershell
$ws = Join-Path $env:APPDATA "CheckLore\CheckLoreWorkspace"
Get-ChildItem $ws
Get-Content (Join-Path $ws "settings.json") -Encoding UTF8
Get-Content (Join-Path $ws "state.json") -Encoding UTF8
```

### 10.6. «Тема или язык применились не везде» (LOGIC-09, VIS-06, VIS-07)

1. Проверь `ThemeService.Apply` — вызывается ли для всех открытых окон.
2. Проверь `Loc` — обновляются ли тексты при смене языка.
3. Проверь `DynamicResource` вместо `StaticResource`.
4. Проверь локальные `Foreground`/`Background` — они перекрывают тему.
5. Проверь открытые диалоги: они могли быть созданы до смены темы.
6. Проверь `MessageBox` — он создаётся с параметрами на момент вызова.

### 10.7. «Диалог с системной рамкой или двумя заголовками» (VIS-08, VIS-09, UX-11)

1. Проверь `MessageBoxCustomParams`:
   - `WindowDecorations = WindowDecorations.BorderOnly`;
   - `Background = AppPanel`;
   - `ButtonDefinitions` с `Да`/`Нет`;
   - `Title` и `Content` не дублируют друг друга.
2. Проверь `MessageBoxHelper` — он должен возвращать `bool`.
3. Проверь `ConfirmDialog` — нет ли второго `TextBlock` с тем же текстом.
4. Проверь `IsDefault`/`IsCancel` у кнопок.
5. Проверь, что диалог не создаёт новое окно с `SystemDecorations=Full`.

### 10.8. Универсальный порядок разбора любого бага

1. **Воспроизведи** — запиши точные шаги.
2. **Локализуй** — определи категорию и ID.
3. **Найди** — grep по ключевым словам.
4. **Прочитай** — файл и соседние классы, а не только одну строку.
5. **Сформулируй гипотезу** — что именно ломается.
6. **Проверь гипотезу** — лог, DevTools, минимальное изменение.
7. **Исправь** — минимальный диф, без попутного рефакторинга.
8. **Проверь** — сборка, запуск, все темы, RU/EN.
9. **Запиши** — ID, причина, commit, дата.

## 11. English Translation / Cross-Reference

**Purpose.** IDs are stable across languages. The Russian tables above are canonical; this section gives English technical wording so an AI can match the same issue against English logs, Avalonia documentation, GitHub issues and source code. Minor IDs are omitted here to keep the reference compact; they keep the same ID and are described in the Russian section.

### 11.1. VIS — Visual

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `VIS-01` | Flicker, blinking, white or black frame during scroll, drag or theme change. | Full visual-tree invalidation or control recreation every frame. Check `InvalidateVisual` in a 60 ms timer, transparent window background, global perf-mode opacity changes, link animation timer. | `InvalidateVisual`, `DispatcherTimer`, `Opacity`, `TransparencyLevelHint`, `SetPerfMode` | Major |
| `VIS-02` | Card exists in data but is not visible on the board. | Control is clipped, offscreen, zero-sized, transparent or covered. Check `Canvas.Left/Top`, `Width/Height`, `IsVisible`, `Opacity`, `ZIndex`, `ClipToBounds`, parent layer, `DataContext`. | `Canvas.SetLeft`, `Bounds`, `IsVisible`, `ZIndex`, `ClipToBounds` | Critical |
| `VIS-03` | Board surface is transparent; desktop shows through. | Floor surface is not opaque. Check `TransparencyLevelHint`, `Background="Transparent"`, `AppBoardBg` alpha, acrylic behind the board. | `TransparencyLevelHint`, `AppBoardBg`, `AcrylicBlur`, `CanvasRoot` | Critical |
| `VIS-04` | Glass is too dark or blurry; text is unreadable, especially in light theme. | Acrylic tint/blur/opacity mismatch; glass resources not adapted to theme. Check `GlassOpacity`, `TintOpacity`, `TintColor`, `GlassResources`. | `GlassOpacity`, `TintOpacity`, `TintColor`, `ApplyGlassResources` | Major |
| `VIS-05` | Link lines render above cards, below them, or flicker. | Z-order of `LinksLayer` vs `CardsLayer`; redraw timing. | `LinksLayer`, `ZIndex`, `UpdateLinks`, `InvalidateVisual` | Major |
| `VIS-06` | An element keeps a color from another theme. | Hardcoded brush instead of dynamic theme resource. Check `Brush.Parse`, `new SolidColorBrush`, local values, `StaticResource`. | `Brush.Parse`, `SolidColorBrush`, `DynamicResource`, `StaticResource` | Major |
| `VIS-07` | White text on white or dark text on dark. | Contrast failure; foreground not updated with theme. Check local `Foreground`, `IsEnabled`, `Opacity`, `ThemeVariant`. | `Foreground`, `ThemeVariant`, `Opacity`, `IsEnabled` | Major |
| `VIS-08` | Window or dialog shows a native system frame/title bar. | Native chrome not disabled. Check `SystemDecorations`, `WindowDecorations`, `ExtendClientAreaToDecorationsHint`, message box params. | `SystemDecorations`, `WindowDecorations`, `ExtendClientArea` | Major |
| `VIS-10` | Toolbar icons are missing, empty squares or dots. | Missing glyph, invalid `Geometry`, incompatible icon pack. `IconPacks.Avalonia` crashes Avalonia 12 with `MissingMethodException`. | `Icons.axaml`, `Path.Data`, `IconPacks`, `tb-icon` | Critical |
| `VIS-13` | UI scale makes text blurry and elements misaligned. | DPI scaling or layout rounding issue. Check `RenderTransform` vs `LayoutTransform`, `UseLayoutRounding`, fixed font sizes. | `LayoutTransform`, `RenderTransform`, `LayoutRounding`, `UiScale` | Major |

### 11.2. UX — Interaction

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `UX-01` | Button, icon or card does not respond to clicks. | Hit testing blocked by overlay or non-hit-testable surface. Check `IsHitTestVisible`, `Background=null`, `IsEnabled`, `ZIndex`, `e.Handled`. | `IsHitTestVisible`, `e.Handled`, `IsEnabled`, `ZIndex` | Critical |
| `UX-02` | Click does not focus the card; keyboard input does not work. | Focus scope or drag logic steals focus. Check `Focusable`, `Focus()`, `FocusManager`, `DataContextChanged`. | `Focusable`, `FocusManager`, `Focus()` | Major |
| `UX-03` | Card jitters or sticks while dragging. | Drag delta in wrong coordinate space; snapping every move; layout invalidation. Check `PointerMoved`, `Canvas.SetLeft`, snap, zoom, pointer capture. | `PointerMoved`, `Canvas.SetLeft`, `Snap`, `PointerCapture` | Critical |
| `UX-04` | Grabbing one card darkens or changes all cards. | Global perf mode applies tint to every card. Check `SetCardsPerfMode` without id list and missing reset on release. | `SetCardsPerfMode`, `SetPerfMode`, `_perfMode`, `Opacity` | Major |
| `UX-05` | Scrolling does not work, jumps or resets. | `ScrollViewer` inside infinite `Canvas`; wheel handled elsewhere. Check `Offset`, `Extent`, `PointerWheelChanged`. | `ScrollViewer`, `Offset`, `PointerWheelChanged`, `Extent` | Major |
| `UX-07` | Hotkeys do not work or trigger the wrong action. | Focus in `TextBox`, wrong window binding, `e.Handled`, keyboard layout. | `KeyBindings`, `KeyGesture`, `OnKeyDown`, `e.Handled` | Major |
| `UX-08` | Double-click does not open the card editor. | `DoubleTapped` suppressed by pointer handling. Check `e.Handled`, drag threshold, `ClickCount`. | `DoubleTapped`, `PointerPressed`, `ClickCount` | Major |
| `UX-10` | Snap/grid makes placement difficult and cannot be disabled. | Snap mode default/threshold/missing Off mode. Check `BoardSnapMode`, `SnapThreshold`, `SnapButton`. | `BoardSnapMode`, `Snap`, `Threshold`, `Magnet` | Major |
| `UX-11` | Enter/Esc/buttons do not work in confirmation dialogs. | Missing default/cancel buttons or dialog result. Check `IsDefault`, `IsCancel`, `ShowDialog`. | `ButtonDefinition`, `IsDefault`, `IsCancel`, `ShowDialog` | Major |

### 11.3. LOGIC — State and MVVM

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `LOGIC-01` | Data changed but UI still shows the old value. | Missing `INotifyPropertyChanged` or collection notification. Check `SetProperty`, `ObservableCollection`, binding mode, `DataContext`. | `ObservableObject`, `SetProperty`, `ObservableCollection`, `Mode=OneTime` | Critical |
| `LOGIC-02` | Old or wrong value was saved. | Stale view model; model not synced before save. Check `ToModel`, `Apply`, `Save`. | `ToModel`, `Apply`, `Save`, `CardItemVm` | Critical |
| `LOGIC-03` | Wrong card is deleted, or too many are deleted. | Selection/id mismatch, stale index, closure capture. | `SelectedCard`, `Id`, `FirstOrDefault`, `RemoveAll` | Critical |
| `LOGIC-04` | Cards duplicate after load or board switch. | Load appends without clearing; duplicate subscriptions. Check `Children.Clear`, `LoadBoard`. | `Children.Clear`, `LoadBoard`, `_cardsLayer` | Major |
| `LOGIC-05` | Link remains after its card is deleted. | Orphan `CardLink`. Check `Board.Links` cleanup and filtering by existing ids. | `CardLink`, `Links`, `RemoveAll`, `Orphan` | Major |
| `LOGIC-06` | Card position/size is not saved. | Visual position not written back to model. Check `Canvas.GetLeft`, `Model.X/Y`, `PointerReleased`, `Save`. | `Canvas.GetLeft`, `Model.X`, `PointerReleased`, `Save` | Major |
| `LOGIC-08` | Undo/Redo restores the wrong state. | Command stack stores mutable references instead of snapshots. | `Undo`, `Redo`, `Stack`, `Clone`, `Snapshot` | Major |
| `LOGIC-09` | Theme or language is not applied to all windows. | Applied only to main window; open windows keep old resources. Check `ThemeService.Apply`, `Loc`, `LanguageChanged`. | `ThemeService.Apply`, `Loc`, `LanguageChanged` | Major |
| `LOGIC-10` | Checklist checkbox does not update status/progress. | Item model does not notify; status computed once. Check `ChecklistPreviewItem`, `Done`, progress. | `Checklist`, `Done`, `Progress`, `Status` | Major |
| `LOGIC-11` | Switching boards loses unsaved changes. | Auto-save missing on board switch. Check `IsDirty`, `SwitchBoard`, autosave timer. | `SwitchBoard`, `IsDirty`, `Save`, `LoadBoard` | Critical |

### 11.4. PERF — Performance

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `PERF-01` | Stutter and freezes while dragging cards, especially with many cards. | Per-pointer-move layout invalidation, acrylic recomposition and LINQ. Check `SetCardsPerfMode`, `UpdateLinks`, throttle. | `PointerMoved`, `SetCardsPerfMode`, `UpdateLinks`, `InvalidateVisual` | Critical |
| `PERF-02` | Board load or app startup is slow. | Synchronous I/O and image decode on UI thread. Check `File.ReadAllText`, `new Bitmap`, async. | `ReadAllText`, `Task.Run`, `Bitmap`, `Deserialize` | Major |
| `PERF-03` | Memory grows and app slows down over time. | Event handler, timer or bitmap leaks. Check `+=` without `-=`, `DispatcherTimer`, `Dispose`. | `ThemeChanged`, `DispatcherTimer`, `Dispose`, `Bitmap` | Major |
| `PERF-04` | Layout jumps or thrashes on resize. | Measure loops or bindings to `ActualWidth`. | `MeasureOverride`, `ActualWidth`, `InvalidateMeasure` | Major |
| `PERF-05` | Glass is expensive; GPU/CPU load is high. | Acrylic surface per card plus blur cost. Check perf mode, `BlurRadius`, number of layers. | `AcrylicInteractiveSurface`, `Blur`, `SetPerfMode` | Major |
| `PERF-06` | CPU is busy while idle. | Animation timer or invalidate loop never stops. Check `LinksLayer` timer. | `DispatcherTimer`, `Tick`, `InvalidateVisual`, `Start`, `Stop` | Major |
| `PERF-07` | Many cards freeze the UI. | No virtualization in `Canvas`; full visual tree per card. | `Canvas`, `VirtualizingStackPanel`, `Children.Add` | Major |
| `PERF-08` | Saving freezes the UI. | Synchronous disk writes on every change; no debounce. | `Save`, `AtomicFile`, `Debounce`, `File.WriteAllText` | Major |

### 11.5. CRASH — Exceptions

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `CRASH-01` | App crashes at startup with `MissingMethodException` or `TypeLoadException`. | NuGet package built against a different Avalonia version. `IconPacks.Avalonia` is built for Avalonia 11. | `MissingMethodException`, `IconPacks`, `ProvideValue`, `startup-error.log` | Critical |
| `CRASH-02` | `XamlParseException`; window does not open or shows a white screen. | Unknown type/property/resource in XAML. Check `xmlns`, `StaticResource`, `x:DataType`. | `XamlParseException`, `StaticResource`, `xmlns`, `x:DataType` | Critical |
| `CRASH-03` | `NullReferenceException` when opening a window/dialog. | `FindControl` returns null before template is applied. | `FindControl`, `InitializeComponent`, `Name=`, `OnApplyTemplate` | Critical |
| `CRASH-04` | Process starts and disappears immediately. | Unhandled exception before window creation; no console. Check `startup-error.log`, `Program.Main`. | `startup-error.log`, `AppDomain.UnhandledException`, `Program.cs` | Critical |
| `CRASH-05` | App hangs or crashes with `StackOverflowException`. | Recursive layout, binding or event loop. | `MeasureOverride`, `InvalidateMeasure`, `PropertyChanged` | Critical |
| `CRASH-06` | `IOException`/`UnauthorizedAccessException` on save. | File locked, invalid path or permissions. | `IOException`, `File.Move`, `AtomicFile`, `.tmp` | Critical |
| `CRASH-07` | Cannot access or create the workspace. | Permissions, read-only path, ACL. | `UnauthorizedAccessException`, `WorkspacePath` | Major |
| `CRASH-08` | `OutOfMemoryException` with large images or boards. | Bitmap/LOH pressure; undisposed bitmaps. | `OutOfMemoryException`, `Bitmap`, `Dispose` | Major |
| `CRASH-09` | Composition/Acrylic crash on some GPUs or RDP. | `AcrylicBlur` unsupported; old driver; transparency. | `AcrylicBlur`, `Composition`, `GPU` | Major |

### 11.6. DATA — Storage and JSON

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `DATA-01` | JSON read error or mojibake instead of Cyrillic. | Encoding/BOM mismatch. Check UTF-8 without BOM, `JavaScriptEncoder`. | `Encoding.UTF8`, `BOM`, `WriteAllText`, `JsonSerializer` | Critical |
| `DATA-02` | Tomes or notes disappeared. | Wrong tomes directory, extension filter, title/filename confusion. | `TomeService`, `TomesDir`, `.md`, `.json` | Critical |
| `DATA-04` | `.tmp` files remain or data is lost during write. | Atomic write not completed. Check `File.Replace`, cleanup. | `AtomicFile`, `.tmp`, `File.Move`, `File.Replace` | Major |
| `DATA-05` | Electron and C# see different data. | Workspace path or JSON format mismatch. | `WorkspaceService`, `CheckLoreWorkspace`, `JsonPropertyName` | Critical |
| `DATA-06` | Settings are not saved or reset. | Save not called on exit; parse error falls back to defaults. | `SettingsService`, `settings.json`, `Save`, `Load` | Major |
| `DATA-08` | Images missing after workspace move. | Absolute paths or missing `images` directory. | `ImageService`, `ImagesDir`, `Src`, `Path.Combine` | Major |
| `DATA-10` | Corrupt JSON causes empty board or crash. | No `try/catch` on deserialize; no backup fallback. | `JsonSerializer.Deserialize`, `JsonException`, `backup` | Critical |
| `DATA-11` | Cyrillic file names or paths break. | Encoding, invalid characters, long path. | `Path`, `Encoding`, `GetInvalidFileNameChars`, `260` | Major |

### 11.7. AVA — Avalonia-specific

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `AVA-001` | `CardControl` is added to `Canvas` but is not visible; it exists in logs/collections. | Zero size, `NaN` position, wrong layer, `IsVisible`/`Opacity`, `ZIndex`, `ClipToBounds`, `DataContext`, `x:DataType`, `InitializeComponent`, background thread. See section 8.1. | `Children.Add`, `Canvas.SetLeft`, `_cardsLayer`, `Bounds`, `IsVisible`, `x:DataType` | Critical |
| `AVA-002` | Bindings are empty; AVLN errors in the log. | `x:DataType`/compiled binding type mismatch. | `x:DataType`, `CompiledBindings`, `AVLN` | Critical |
| `AVA-003` | `Canvas.Left`/`Top` are ignored. | Attached property set on wrong element; parent is not a `Canvas`. | `Canvas.SetLeft`, `Canvas.GetLeft`, `Canvas` | Major |
| `AVA-004` | `ItemsControl` shows no items. | Missing `ItemsSource`, `ItemTemplate` or wrong `ItemsPanel`. | `ItemsControl`, `ItemsSource`, `ItemTemplate` | Major |
| `AVA-005` | `TransparencyLevelHint` does not work; window is black. | Platform unsupported or opaque background. | `TransparencyLevelHint`, `AcrylicBlur`, `Background` | Major |
| `AVA-006` | `AcrylicInteractiveSurface` does not render. | Zero size, covered by opaque border, composition unavailable. | `AcrylicInteractiveSurface`, `Material`, `Bounds` | Major |
| `AVA-008` | `FindControl` returns null. | Name mismatch, template not applied, control inside `DataTemplate`. | `FindControl`, `Name`, `OnApplyTemplate` | Major |
| `AVA-009` | UI modified from a background thread; random crashes. | UI thread violation. | `Dispatcher.UIThread`, `CheckAccess`, `Invoke`, `Task.Run` | Critical |
| `AVA-010` | `StaticResource`/`DynamicResource` not found. | Missing dictionary or key typo. | `StaticResource`, `DynamicResource`, `MergedDictionaries` | Major |
| `AVA-011` | Window decorations behave incorrectly. | `SystemDecorations`, `WindowDecorations`, extended client area. | `SystemDecorations`, `WindowDecorations`, `ExtendClientArea` | Major |
| `AVA-014` | `RenderTransform` clips the element or offsets hit testing. | Transform does not affect layout. | `RenderTransform`, `LayoutTransform`, `ClipToBounds` | Major |

### 11.8. Entity-specific English reference

| ID | English symptom | Technical cause / what to check | Keywords | Severity |
|---|---|---|---|---|
| `CARD-01` | Card saves without text/title. | VM changes not copied to `CardItem`. | `CardEditDialog`, `ToModel`, `Apply`, `Save` | Critical |
| `CARD-02` | Card type is lost or changed. | `CardItem.Type` overwritten or not cloned. | `Type`, `note`, `frame`, `Clone` | Critical |
| `CARD-06` | Duplicate card ids overwrite each other. | Empty/duplicated `Id`. | `Id`, `Guid.NewGuid`, `Clone` | Critical |
| `FRAME-01` | Frame covers cards. | Frame layer above cards or opaque background. | `FramesLayer`, `CardsLayer`, `ZIndex` | Critical |
| `FRAME-07` | Deleting a frame deletes or does not delete its cards. | Undefined cascade behavior. | `Delete`, `Remove`, `Cascade` | Critical |
| `LINK-01` | Link points to a deleted card. | Orphan `CardLink`. | `CardLink`, `Links`, `RemoveAll` | Major |
| `LINK-02` | Link does not follow the card. | Redraw not triggered on geometry change. | `UpdateLinks`, `OnItemGeometryChanged` | Major |
| `TOME-01` | Tome saves to the wrong file or not at all. | Save path/title mismatch; `TomeService` failure. | `TomeService`, `Save`, `FilePath` | Critical |
| `TOME-02` | Text lost when switching Markdown/checklist mode. | Buffer overwritten by mode switch. | `LoadTextIntoCurrentMode`, `ApplyModeUi` | Critical |
| `TOME-08` | Unsaved changes lost on close. | Close does not check `_dirty`. | `Closing`, `_dirty`, `Save` | Critical |
| `TOME-09` | Cyrillic text becomes mojibake. | Encoding/BOM mismatch. | `Encoding.UTF8`, `ReadAllText`, `BOM` | Critical |

### 11.9. Glossary RU → EN

| Русский термин | English term |
|---|---|
| мерцание, мигание | flicker, blinking |
| наложение | overlap, z-order issue |
| обрезка | clipping |
| прозрачность | transparency, opacity |
| размытие | blur |
| стекло | glass, acrylic |
| рамка окна | window frame, chrome, decorations |
| карточка | card, note |
| рамка (на доске) | frame |
| связь | link, connector |
| доска | board |
| том | tome, note document |
| чек-лист | checklist |
| перетаскивание | drag and drop |
| залипание | sticking, jitter |
| дёргается | jitters, stutters |
| фриз | freeze, stutter |
| утечка памяти | memory leak |
| падение | crash |
| вылет | crash, unexpected exit |
| сохранение | save, persistence |
| настройки | settings, preferences |
| автозапуск | autostart, run at login |
| трей | system tray |
| горячие клавиши | hotkeys, shortcuts |
| масштаб UI | UI scale, DPI scaling |
| тема | theme |
| язык | language, localization |
| подтверждение | confirmation dialog |
| поле ввода | input field, text box |

## 12. История изменений словаря

### 12.1. Версии

| Версия | Дата | Изменения |
|---|---|---|
| 1.0 | 2026-11-16 | Создан словарь. Добавлены 14 `VIS`, 12 `UX`, 11 `LOGIC`, 9 `PERF`, 9 `CRASH`, 11 `DATA`, 14 `AVA`, 8 `CARD`, 7 `FRAME`, 6 `LINK`, 10 `TOME`. Добавлены карта сущностей, диагностические сценарии и English cross-reference. |

| 1.1 | 2026-11-16 | Добавлены `VIS-15`..`VIS-17`, `UX-13`, `UX-14`, `LOGIC-12` (палитра ColorPicker, применение цвета связей, открытие папок, тема/рамка диалога создания доски, перенос из «Неразмещённых» в папку). Обновлена статистика. |

### 12.2. Известные исправления (привязка к коммитам)

| ID | Симптом | Фактическая причина | Исправление | Commit | Дата |
|---|---|---|---|---|---|
| `VIS-03` | Доска просвечивала, был виден рабочий стол | Прозрачный режим окна и прозрачный фон «пола» | Убран `WindowTransparencyLevel.Transparent`, непрозрачные `Bg`/`BoardBg`, облегчённое стекло карточек | `0f663b2` | 2026-11 |
| `UX-03` | Карточка дёргалась при перетаскивании | Acrylic пересчитывался на каждом кадре | Perf mode на время drag/resize | `4f8699a` | 2026-11 |
| `UX-04` | При захвате темнели все карточки | `SetCardsPerfMode` применялся ко всем без списка id | Perf mode только для активных карточек, faux-glass tint | `c2f3274` | 2026-11 |
| `PERF-01` | Фризы при drag | Перерисовка стекла и связей каждый кадр | Отключение acrylic на время drag, восстановление после release | `4f8699a`, `c2f3274` | 2026-11 |
| `PERF-05` | Стекло грузило GPU | `AcrylicInteractiveSurface` на каждой карточке | Perf mode и более дешёвый вариант стекла | `c2f3274` | 2026-11 |
| `CRASH-01` | Падение при старте с `MissingMethodException` | `IconPacks.Avalonia` собран под Avalonia 11 | Пакет удалён, иконки заменены на встроенные `Path` | `09be788` | 2026-11 |
| `VIS-10` | Иконки тулбара не отображались | Несовместимый icon pack и отсутствующие глифы | Векторные иконки в `Styles/Icons.axaml` | `09be788` | 2026-11 |
| `VIS-08` | У подтверждения была системная рамка | Дефолтные параметры `MessageBox` | `WindowDecorations.BorderOnly`, кастомный фон | `5ca367b`, `09be788` | 2026-11 |
| `VIS-09` | В диалоге дублировался заголовок | `Title` и `Content` совпадали | Русские `Да`/`Нет`, один заголовок, `MessageBoxHelper` | `5ca367b`, `09be788` | 2026-11 |
| `UX-11` | Enter/Esc не работали в подтверждении | Не заданы `IsDefault`/`IsCancel` | `ButtonDefinition` с `IsDefault`/`IsCancel` | `5ca367b` | 2026-11 |
| `UX-10` | Магнит мешал ставить карточки | `BoardSnapMode` по умолчанию был `Grid` | По умолчанию `Off`, кнопка `#` циклична | `0f663b2` | 2026-11 |
| `DATA-05` | Electron и C# видели разные данные | Не совпадал путь workspace | `%APPDATA%\CheckLore\CheckLoreWorkspace`, UTF-8 без BOM | ранее | 2026-11 |

### 12.3. Шаблон новой записи

```markdown
### YYYY-MM-DD — ID

- **Симптом:** что видел пользователь.
- **Причина:** фактическая техническая причина.
- **Файлы:** какие файлы изменены.
- **Исправление:** что именно сделано.
- **Commit:** хеш.
- **Проверка:** сборка, запуск, темы, RU/EN.
```

### 12.4. Статистика словаря

| Категория | Количество ID |
|---|---|
| VIS | 17 |
| UX | 15 |
| LOGIC | 12 |
| PERF | 9 |
| CRASH | 9 |
| DATA | 11 |
| AVA | 14 |
| CARD | 8 |
| FRAME | 7 |
| LINK | 6 |
| TOME | 10 |
| **Итого** | **118** |

### 12.5. Правила ведения

1. Новый баг — новый ID в конце категории.
2. Старые ID не удалять и не переиспользовать.
3. После фикса — запись в раздел 12.2 с commit и датой.
4. В commit message указывать ID: `fix(AVA-001): ...`.
5. После каждого фикса проверять все 11 тем и оба языка.
6. Держать `ПАМЯТКА.md` и этот словарь синхронными.
7. Если симптом не подходит ни под одну категорию — добавить новую категорию, а не силу втискивать в старую.

---

## Конец словаря

Если пользователь сказал **«Словарь»** или назвал **ID** — ты уже читаешь нужный файл. Дальше: найди ID, открой указанные файлы, проверь ключевые слова, исправь причину, обнови историю.

**Главное правило CheckLore:** сначала воспроизводимый симптом и ID, потом код. Не наоборот.

