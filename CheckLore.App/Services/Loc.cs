using System;
using System.Collections.Generic;

namespace CheckLore.App.Services;

/// <summary>
/// Простая локализация RU/EN (паритет с Electron renderer/i18n).
/// Ключи совместимы с renderer/locales/*.js где возможно.
/// </summary>
public static class Loc
{
    public static event Action? LanguageChanged;
    public static string CurrentLanguage { get; private set; } = "ru";

    private static readonly Dictionary<string, string> Ru = new(StringComparer.OrdinalIgnoreCase)
    {
        ["app_name"]="CheckLore", ["welcome_sub"]="Визуальная доска",
        ["btn_create_board"]="Создать доску", ["btn_browse_boards"]="Обзор досок", ["btn_resume_last"]="Продолжить с последней",
        ["m_file"]="Файл", ["m_card"]="Карточка", ["m_edit"]="Правка", ["m_view"]="Вид", ["m_window"]="Окно", ["m_help"]="Справка",
        ["menu_save_board"]="Сохранить доску", ["menu_export_json"]="Экспорт доски (JSON)", ["menu_export_png"]="Экспорт в PNG", ["menu_import_json"]="Импорт доски (JSON)",
        ["menu_tome_manager"]="Менеджер томов", ["menu_browse_boards"]="Обзор досок", ["menu_settings"]="Настройки", ["menu_quit"]="Выход",
        ["menu_create_image"]="Создать изображение (заглушка)",
        ["menu_undo"]="Отменить", ["menu_redo"]="Вернуть", ["menu_copy"]="Копировать", ["menu_paste"]="Вставить",
        ["menu_duplicate"]="Дублировать", ["menu_select_all"]="Выделить всё", ["menu_delete"]="Удалить выделенное",
        ["menu_zoom_in"]="Приблизить", ["menu_zoom_out"]="Отдалить", ["menu_zoom_100"]="Масштаб 100%", ["menu_fit"]="Вписать доску",
        ["menu_view_board"]="Режим: Доска", ["menu_view_kanban"]="Режим: Канбан", ["menu_view_calendar"]="Режим: Календарь",
        ["menu_snap_off"]="Привязка: Свободно", ["menu_snap_grid"]="Привязка: Сетка 50×50", ["menu_snap_board"]="Привязка: Магнит к карточкам",
        ["menu_theme"]="Сменить тему",
        ["menu_win_min"]="Свернуть", ["menu_win_max"]="Развернуть / Восстановить", ["menu_win_close"]="Закрыть",
        ["menu_help_hotkeys"]="Горячие клавиши", ["menu_help_tutorial"]="Подробный туториал",
        ["menu_help_analytics"]="Аналитика доски", ["menu_help_about"]="О программе",
        ["tb_undo"]="Отменить", ["tb_redo"]="Вернуть", ["tb_search"]="Поиск по доске", ["tb_search_global"]="Поиск по томам",
        ["tb_filter"]="Фильтры", ["tb_tomes"]="Менеджер томов", ["tb_export"]="Экспорт доски", ["tb_export_png"]="Экспорт в PNG",
        ["tb_analytics"]="Аналитика доски", ["tb_snap"]="Привязка",
        ["tb_view_board"]="Доска", ["tb_view_kanban"]="Канбан", ["tb_view_calendar"]="Календарь",
        ["tb_zoom_out"]="Отдалить", ["tb_zoom_reset"]="Сброс 100%", ["tb_zoom_in"]="Приблизить", ["tb_fit"]="Вписать",
        ["tb_save"]="Сохранить", ["tb_switch"]="Другая доска", ["tb_settings"]="Настройки", ["tb_help"]="Справка", ["tb_theme"]="Сменить тему",
        ["tool_select"]="Выделение и перемещение (V)", ["tool_pan"]="Панорама холста (H)", ["tool_zoom"]="Масштабирование (Z)",
        ["tool_note"]="Создать заметку (N)", ["tool_paragraph"]="Создать абзац (P)", ["tool_tome"]="Создать текстовый том (B)",
        ["tool_image"]="Загрузить изображение (I)", ["tool_link"]="Добавить веб-ссылку (L)", ["tool_frame"]="Создать область (R)",
        ["tool_checklist"]="Создать чек-лист (K)",
        ["ctx_new_note"]="Создать заметку", ["ctx_new_para"]="Создать абзац", ["ctx_new_tome"]="Создать том",
        ["ctx_new_link"]="Добавить ссылку", ["ctx_new_image"]="Добавить изображение", ["ctx_new_frame"]="Создать область",
        ["ctx_new_checklist"]="Создать чек-лист",
        ["ctx_copy"]="Копировать", ["ctx_paste"]="Вставить", ["ctx_duplicate"]="Дублировать", ["ctx_delete_multi"]="Удалить выделенные",
        ["ctx_delete"]="Удалить", ["ctx_open"]="Открыть", ["ctx_edit"]="Редактировать", ["ctx_rename"]="Переименовать",
        ["ctx_status"]="Статус", ["ctx_labels"]="Метки...", ["ctx_change_theme"]="Сменить тему",
        ["ctx_hide"]="Скрыть", ["ctx_show"]="Показать", ["ctx_lock"]="Заблокировать", ["ctx_unlock"]="Разблокировать",
        ["btn_ok"]="OK", ["btn_cancel"]="Отмена", ["btn_close"]="Закрыть", ["btn_delete"]="Удалить", ["btn_save"]="Сохранить",
        ["type_note"]="Заметка", ["type_paragraph"]="Абзац", ["type_tome"]="Том", ["type_image"]="Картинка", ["type_link"]="Ссылка", ["type_frame"]="Область", ["type_checklist"]="Чек-лист",
        ["status_todo"]="К выполнению", ["status_in_progress"]="В работе", ["status_done"]="Готово", ["status_cancelled"]="Отменено",
        ["props_title"]="Свойства", ["props_empty"]="Ничего не выбрано", ["props_empty_sub"]="Выделите карточку на доске, чтобы увидеть её параметры",
        ["set_title"]="Настройки CheckLore", ["set_done"]="Готово",
        ["set_appearance"]="Внешний вид", ["set_general"]="Общие", ["set_tomes"]="Текстовые тома",
        ["theme_label"]="Тема оформления", ["set_language"]="Язык / Language", ["set_language_desc"]="Язык интерфейса программы",
        ["lang_ru"]="Русский", ["lang_en"]="English",
        ["toast_saved"]="Сохранено", ["toast_save_error"]="Ошибка сохранения",
        ["cal_today"]="Сегодня", ["cal_week"]="Неделя", ["cal_month"]="Месяц", ["cal_empty"]="Откройте доску, чтобы увидеть календарь",
        ["open_board_first"]="Сначала откройте доску.",
        ["m_add_card"]="+ Карточка", ["add_card"]="+ Карточка",
    };

    private static readonly Dictionary<string, string> En = new(StringComparer.OrdinalIgnoreCase)
    {
        ["app_name"]="CheckLore", ["welcome_sub"]="Visual Board",
        ["btn_create_board"]="Create Board", ["btn_browse_boards"]="Browse Boards", ["btn_resume_last"]="Resume Last",
        ["m_file"]="File", ["m_card"]="Card", ["m_edit"]="Edit", ["m_view"]="View", ["m_window"]="Window", ["m_help"]="Help",
        ["menu_save_board"]="Save Board", ["menu_export_json"]="Export Board (JSON)", ["menu_export_png"]="Export to PNG", ["menu_import_json"]="Import Board (JSON)",
        ["menu_tome_manager"]="Tome Manager", ["menu_browse_boards"]="Browse Boards", ["menu_settings"]="Settings", ["menu_quit"]="Quit",
        ["menu_create_image"]="Create image (placeholder)",
        ["menu_undo"]="Undo", ["menu_redo"]="Redo", ["menu_copy"]="Copy", ["menu_paste"]="Paste",
        ["menu_duplicate"]="Duplicate", ["menu_select_all"]="Select All", ["menu_delete"]="Delete Selected",
        ["menu_zoom_in"]="Zoom In", ["menu_zoom_out"]="Zoom Out", ["menu_zoom_100"]="Zoom 100%", ["menu_fit"]="Fit Board",
        ["menu_view_board"]="Mode: Board", ["menu_view_kanban"]="Mode: Kanban", ["menu_view_calendar"]="Mode: Calendar",
        ["menu_snap_off"]="Snap: Free (slide)", ["menu_snap_grid"]="Snap: Grid 50×50", ["menu_snap_board"]="Snap: Magnet to cards",
        ["menu_theme"]="Toggle Theme",
        ["menu_win_min"]="Minimize", ["menu_win_max"]="Maximize / Restore", ["menu_win_close"]="Close",
        ["menu_help_hotkeys"]="Hotkeys", ["menu_help_tutorial"]="Detailed Tutorial",
        ["menu_help_analytics"]="Board Analytics", ["menu_help_about"]="About",
        ["tb_undo"]="Undo", ["tb_redo"]="Redo", ["tb_search"]="Search Board", ["tb_search_global"]="Search Tomes",
        ["tb_filter"]="Filters", ["tb_tomes"]="Tome Manager", ["tb_export"]="Export Board", ["tb_export_png"]="Export to PNG",
        ["tb_analytics"]="Board Analytics", ["tb_snap"]="Snap",
        ["tb_view_board"]="Board", ["tb_view_kanban"]="Kanban", ["tb_view_calendar"]="Calendar",
        ["tb_zoom_out"]="Zoom Out", ["tb_zoom_reset"]="Reset 100%", ["tb_zoom_in"]="Zoom In", ["tb_fit"]="Fit",
        ["tb_save"]="Save", ["tb_switch"]="Switch Board", ["tb_settings"]="Settings", ["tb_help"]="Help", ["tb_theme"]="Toggle Theme",
        ["tool_select"]="Select and move (V)", ["tool_pan"]="Pan canvas (H)", ["tool_zoom"]="Zoom (Z)",
        ["tool_note"]="Create note (N)", ["tool_paragraph"]="Create paragraph (P)", ["tool_tome"]="Create text tome (B)",
        ["tool_image"]="Upload image (I)", ["tool_link"]="Add web link (L)", ["tool_frame"]="Create frame (R)",
        ["tool_checklist"]="Create checklist (K)",
        ["ctx_new_note"]="Create note", ["ctx_new_para"]="Create paragraph", ["ctx_new_tome"]="Create tome",
        ["ctx_new_link"]="Add link", ["ctx_new_image"]="Add image", ["ctx_new_frame"]="Create frame",
        ["ctx_new_checklist"]="Create checklist",
        ["ctx_copy"]="Copy", ["ctx_paste"]="Paste", ["ctx_duplicate"]="Duplicate", ["ctx_delete_multi"]="Delete selected",
        ["ctx_delete"]="Delete", ["ctx_open"]="Open", ["ctx_edit"]="Edit", ["ctx_rename"]="Rename",
        ["ctx_status"]="Status", ["ctx_labels"]="Labels...", ["ctx_change_theme"]="Change Theme",
        ["ctx_hide"]="Hide", ["ctx_show"]="Show", ["ctx_lock"]="Lock", ["ctx_unlock"]="Unlock",
        ["btn_ok"]="OK", ["btn_cancel"]="Cancel", ["btn_close"]="Close", ["btn_delete"]="Delete", ["btn_save"]="Save",
        ["type_note"]="Note", ["type_paragraph"]="Paragraph", ["type_tome"]="Tome", ["type_image"]="Image", ["type_link"]="Link", ["type_frame"]="Frame", ["type_checklist"]="Checklist",
        ["status_todo"]="To do", ["status_in_progress"]="In progress", ["status_done"]="Done", ["status_cancelled"]="Cancelled",
        ["props_title"]="Properties", ["props_empty"]="Nothing selected", ["props_empty_sub"]="Select a card on the board to see its properties",
        ["set_title"]="CheckLore Settings", ["set_done"]="Done",
        ["set_appearance"]="Appearance", ["set_general"]="General", ["set_tomes"]="Tomes & Editor",
        ["theme_label"]="Theme", ["set_language"]="Language / Язык", ["set_language_desc"]="Interface language",
        ["lang_ru"]="Русский", ["lang_en"]="English",
        ["toast_saved"]="Saved", ["toast_save_error"]="Save error",
        ["cal_today"]="Today", ["cal_week"]="Week", ["cal_month"]="Month", ["cal_empty"]="Open a board to see the calendar",
        ["open_board_first"]="Open a board first.",
        ["m_add_card"]="+ Card", ["add_card"]="+ Card",
    };

    public static string T(string key)
    {
        var dict = string.Equals(CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase) ? En : Ru;
        return dict.TryGetValue(key, out var v) ? v : (Ru.TryGetValue(key, out v) ? v : key);
    }

    public static void SetLanguage(string? lang)
    {
        var norm = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
        if (norm == CurrentLanguage) return;
        CurrentLanguage = norm;
        try { LanguageChanged?.Invoke(); } catch { }
    }
}
