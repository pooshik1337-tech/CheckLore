using System.Text.Json;
using CheckLore.Core.Models;
using CheckLore.Core.Constants;

namespace CheckLore.Core.Services;

/// <summary>
/// Шаблоны досок: структурированные рабочие пространства с зонами (Frame) и карточками.
/// </summary>
public static class BoardTemplates
{
    private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private static string NewId() => "i" + Guid.NewGuid().ToString("N")[..8];

    public static Board Create(string name, string? template)
    {
        var b = new Board { Name = name, Width = 2500, Height = 2500 };

        switch (template)
        {
            case "writer":
                FillWriter(b); break;
            case "smm":
            case "marketing":
                FillSmm(b); break;
            case "artist":
            case "photo":
                FillArtist(b); break;
            case "startup":
                FillStartup(b); break;
            case "developer":
                FillDeveloper(b); break;
            case "student":
            case "science":
                FillStudent(b); break;
            case "designer":
                FillDesigner(b); break;
            case "musician":
            case "music":
            case "video":
                FillMusician(b); break;
            case "manager":
                FillManager(b); break;
            case "gamedev":
                FillGameDev(b); break;
            case "crypto":
            case "finance":
                FillCrypto(b); break;
            case "event":
            case "wedding":
                FillEvent(b); break;
            case "hr":
                FillHr(b); break;
            case "renovation":
                FillRenovation(b); break;
            case "recipe":
                FillRecipe(b); break;
            case "dnd":
            case "world":
                FillDnd(b); break;
            case "travel":
                FillTravel(b); break;
            case "fitness":
                FillFitness(b); break;
            case "goals":
                FillGoals(b); break;
            default:
                FillDefault(b); break;
        }

        b.Normalize();
        return b;
    }

    // ---------------------------------------------------------------- helpers

    private static StatusDefinition St(string id, string label, string color, string? title = null) =>
        new() { Id = id, Label = label, Title = title ?? label, Color = color };

    private static CardItem Frame(string id, string title, double x, double y, double w, double h,
                                  string border, string background)
    {
        var c = new CardItem
        {
            Id = id,
            Type = "frame",
            X = x, Y = y, W = w, H = h,
            Title = title,
            Collapsed = false,
        };
        c.SetFrameColor(new FrameColor { Background = background, Border = border });
        return c;
    }

    private static CardItem Note(string id, string title, string content,
                                 double x, double y, string? status, string? tag,
                                 string[]? labels = null, string? color = null,
                                 string? deadline = null)
    {
        var c = new CardItem
        {
            Id = id, Type = "note",
            X = x, Y = y, W = 240, H = 140,
            Title = title, Content = content,
            Status = status, Tag = tag,
            Labels = labels?.ToList() ?? new(),
            Deadline = deadline,
            CreatedAt = Now(),
            AutoSize = true,
        };
        if (color is not null) c.SetSimpleColor(color);
        return c;
    }

    private static CardItem Paragraph(string id, string title, string content,
                                      double x, double y, double w, double h,
                                      string? tag, string? status = null)
    {
        return new CardItem
        {
            Id = id, Type = "paragraph",
            X = x, Y = y, W = w, H = h,
            Title = title, Content = content,
            Tag = tag, Status = status,
            CreatedAt = Now(),
            AutoSize = true,
        };
    }

    private static CardItem LinkCard(string id, string title, string url,
                                     double x, double y, string? tag, string? status = null)
    {
        return new CardItem
        {
            Id = id, Type = "link",
            X = x, Y = y, W = 220, H = 90,
            Title = title, Url = url, Tag = tag, Status = status,
            CreatedAt = Now(),
            AutoSize = true,
        };
    }

    private static CardItem TomeCard(string id, string title, string preview,
                                     double x, double y, string? tag, string? status = null)
    {
        return new CardItem
        {
            Id = id, Type = "tome",
            X = x, Y = y, W = 240, H = 130,
            Title = title, Preview = preview,
            FilePath = "", TomeType = "markdown",
            Tag = tag, Status = status,
            CreatedAt = Now(),
            AutoSize = false,
        };
    }

    private static CardItem ImageCard(string id, string title, double x, double y,
                                      double w, double h, string? tag)
    {
        return new CardItem
        {
            Id = id, Type = "image",
            X = x, Y = y, W = w, H = h,
            Src = "", Title = title, Tag = tag,
            CreatedAt = Now(),
            AutoSize = false,
        };
    }

    private static CardLink Link(string from, string to) =>
        new() { Id = NewId(), From = from, To = to };

    // ---------------------------------------------------------------- writer
    private static void FillWriter(Board b)
    {
        b.Statuses = new()
        {
            St("idea", "Идея", "#8b5cf6"),
            St("draft", "Черновик", "#3b82f6"),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Черновики", 40, 40, 420, 440, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Сцена / глава 1", "Черновик первой сцены.", 70, 95, "draft", "Текст"),
            Paragraph(NewId(), "Набросок текста", "Разверните идею в абзац...", 94, 245, 320, 150, "Текст", "draft"),
            Note(NewId(), "Правки", "Что нужно доработать.", 118, 410, "inprogress", "Текст"),

            Frame(NewId(), "Персонажи", 490, 40, 400, 440, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Протагонист", "Цели, страхи, мотивация.", 520, 95, "draft", "Персонаж"),
            Note(NewId(), "Антагонист", "Конфликт и мотивы.", 544, 245, "idea", "Персонаж"),
            TomeCard(NewId(), "Досье персонажа", "Двойной клик — открыть", 568, 375, "Персонаж", "draft"),

            Frame(NewId(), "Лор и Мир", 920, 40, 420, 440, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Локация", "Ключевые места и атмосфера.", 950, 95, "draft", "Мир"),
            Paragraph(NewId(), "Правила мира", "Законы, история, ограничения.", 974, 235, 320, 150, "Мир", "draft"),
            Note(NewId(), "Хронология", "Важные события.", 998, 400, "idea", "Мир"),

            Frame(NewId(), "Вдохновение", 40, 510, 520, 320, "#b197fc", "rgba(177,151,252,.08)"),
            LinkCard(NewId(), "Статья / референс", "https://example.com", 70, 565, "Вдохновение"),
            LinkCard(NewId(), "Материал для идеи", "https://example.com", 310, 565, "Вдохновение"),
            Note(NewId(), "Цитата / идея", "Запишите вдохновляющую мысль.", 70, 670, "idea", "Вдохновение"),

            // На холсте
            Note(NewId(), "Быстрая идея", "Мысль прямо на доске.", 600, 540, "idea", "Черновик"),
            Note(NewId(), "Задача сегодня", "Свободная карточка вне зон.", 860, 540, "inprogress", "Задача", new[] { "important" }),
        });
    }

    // ---------------------------------------------------------------- smm
    private static void FillSmm(Board b)
    {
        b.Statuses = new()
        {
            St("idea", "Идея", "#ec4899"),
            St("plan", "В плане", "#3b82f6"),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Идеи", 40, 40, 380, 360, "#f783ac", "rgba(247,131,172,.08)"),
            Note(NewId(), "Идея поста", "Тема и формат.", 70, 95, "idea", "Идея"),
            Note(NewId(), "Рубрика / формат", "Серия, сторис, рилс.", 94, 235, "idea", "Идея"),

            Frame(NewId(), "Контент-план", 450, 40, 520, 360, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Пост #1", "Тема и дата публикации.", 480, 95, "plan", "Пост", null, null, "2026-11-01"),
            Note(NewId(), "Сторис / рилс", "Формат и дедлайн.", 504, 235, "plan", "Контент", null, null, "2026-11-03"),
            Paragraph(NewId(), "Темы недели", "Ключевые темы и месседжи.", 730, 95, 210, 240, "План", "plan"),

            Frame(NewId(), "Написано", 1000, 40, 380, 360, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Готовый текст", "Финальная версия поста.", 1030, 95, StatusConstants.Done, "Текст"),
            Paragraph(NewId(), "Черновик копирайта", "Текст в работе.", 1054, 225, 280, 140, "Текст", "inprogress"),

            Frame(NewId(), "Визуал", 40, 430, 520, 320, "#ffa94d", "rgba(255,169,77,.08)"),
            LinkCard(NewId(), "Референс / макет", "https://example.com", 70, 485, "Визуал"),
            LinkCard(NewId(), "Сток / источник", "https://example.com", 310, 485, "Визуал"),
            Note(NewId(), "Бриф на визуал", "Что нужно подготовить.", 70, 600, "inprogress", "Визуал"),

            // На холсте
            Note(NewId(), "Срочная задача", "Действие прямо на доске.", 600, 460, "inprogress", "Задача", new[] { "important" }),
            Note(NewId(), "Инсайт", "Наблюдение/идея.", 860, 460, "idea", "Заметка"),
        });
    }

    // ---------------------------------------------------------------- artist
    private static void FillArtist(Board b)
    {
        b.Statuses = new()
        {
            St(StatusConstants.Todo, "К выполнению", StatusConstants.TodoColor),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Review, "На проверке", StatusConstants.ReviewColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Мудборд", 40, 40, 420, 360, "#b197fc", "rgba(177,151,252,.08)"),
            LinkCard(NewId(), "Референс 1", "https://example.com", 70, 95, "Референс"),
            LinkCard(NewId(), "Референс 2", "https://example.com", 250, 95, "Референс"),
            Note(NewId(), "Палитра / настроение", "Цвета, стиль, атмосфера.", 70, 215, "idea", "Мудборд"),

            Frame(NewId(), "Скетчи", 490, 40, 420, 360, "#4dabf7", "rgba(77,171,247,.08)"),
            Note(NewId(), "Скетч A", "Поиск формы и композиции.", 520, 95, "inprogress", "Скетч"),
            Note(NewId(), "Скетч B", "Вариант/идея.", 544, 235, StatusConstants.Todo, "Скетч"),
            Paragraph(NewId(), "Заметки по композиции", "Пропорции, ракурс, акценты.", 760, 95, 120, 240, "Скетч", "inprogress"),

            Frame(NewId(), "Заказы", 940, 40, 420, 520, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Заказ #1", "Бриф и дедлайн.", 970, 95, "inprogress", "Заказ"),
            Note(NewId(), "Заказ #2", "Ожидает старта.", 994, 235, StatusConstants.Todo, "Заказ"),
            Note(NewId(), "Правки / сдача", "На проверке у клиента.", 1018, 375, StatusConstants.Review, "Заказ"),

            // На холсте
            Note(NewId(), "Идея", "Свободная мысль на доске.", 70, 440, StatusConstants.Todo, "Идея"),
            LinkCard(NewId(), "Вдохновение", "https://example.com", 310, 440, "Референс"),
        });
    }

    // ---------------------------------------------------------------- startup
    private static void FillStartup(Board b)
    {
        b.Statuses = new()
        {
            St("idea", "Идея", "#8b5cf6"),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St("testing", "Проверка", "#f59e0b"),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Гипотезы", 40, 40, 420, 360, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Гипотеза #1", "Что проверяем и почему.", 70, 95, "idea", "Гипотеза"),
            Note(NewId(), "Гипотеза #2", "В процессе проверки.", 94, 235, "testing", "Гипотеза"),
            Paragraph(NewId(), "Критерий успеха", "Как поймём, что гипотеза верна.", 310, 95, 120, 240, "Гипотеза", "idea"),

            Frame(NewId(), "MVP Фичи", 490, 40, 420, 360, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Фича A", "Ключевая ценность MVP.", 520, 95, "inprogress", "Продукт"),
            Note(NewId(), "Фича B", "Следующий приоритет.", 544, 235, "idea", "Продукт"),
            TomeCard(NewId(), "Спека MVP", "Двойной клик — открыть", 740, 95, "Продукт", "inprogress"),

            Frame(NewId(), "Маркетинг", 940, 40, 420, 360, "#f783ac", "rgba(247,131,172,.08)"),
            Note(NewId(), "Канал / кампания", "Где ищем первых пользователей.", 970, 95, "idea", "Маркетинг"),
            LinkCard(NewId(), "Лендинг / ресурс", "https://example.com", 994, 235, "Маркетинг"),
            Note(NewId(), "Сообщение ЦА", "Ценность в одном предложении.", 1150, 95, "inprogress", "Маркетинг"),

            Frame(NewId(), "Метрики", 40, 430, 520, 300, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "North Star", "Главная метрика продукта.", 70, 485, "inprogress", "Метрики"),
            Note(NewId(), "KPI #1", "Показатель и цель.", 310, 485, "testing", "Метрики"),
            Paragraph(NewId(), "Как измеряем", "Источники данных и частота.", 70, 615, 440, 90, "Метрики", "inprogress"),

            // На холсте
            Note(NewId(), "Следующий шаг", "Действие прямо на доске.", 600, 460, "inprogress", "Фокус", new[] { "important" }),
            Note(NewId(), "Риск / инсайт", "Наблюдение или риск.", 860, 460, "idea", "Заметка"),
        });
    }

    // ---------------------------------------------------------------- developer (new)
    private static void FillDeveloper(Board b)
    {
        b.Statuses = new()
        {
            St("backlog", "Backlog", "#6b7280"),
            St("inprogress", "In Progress", StatusConstants.InProgressColor),
            St(StatusConstants.Review, "Code Review", StatusConstants.ReviewColor),
            St(StatusConstants.Done, StatusConstants.Done, StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Backlog", 40, 40, 360, 420, "#868e96", "rgba(134,142,150,.08)"),
            Note(NewId(), "Задача #1", "Описание и критерии готовности.", 70, 95, "backlog", "Задача"),
            Note(NewId(), "Задача #2", "Следующий элемент бэклога.", 94, 235, "backlog", "Задача"),
            Note(NewId(), "Техдолг", "Рефакторинг/улучшение.", 118, 375, "backlog", "Техдолг"),

            Frame(NewId(), "In Progress", 430, 40, 360, 420, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Фича в работе", "Текущая реализация.", 460, 95, "inprogress", "Задача"),
            Paragraph(NewId(), "Заметки по реализации", "Детали, решения, ссылки.", 484, 235, 280, 150, "Заметки", "inprogress"),

            Frame(NewId(), "Code Review", 820, 40, 360, 420, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "PR на ревью", "Ожидает проверки.", 850, 95, StatusConstants.Review, "PR"),
            Note(NewId(), "Замечания", "Что нужно поправить.", 874, 235, StatusConstants.Review, "PR"),
            LinkCard(NewId(), "Ссылка на PR/репо", "https://example.com", 898, 365, "PR"),

            Frame(NewId(), "Баги", 1210, 40, 360, 420, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Баг #1", "Шаги воспроизведения.", 1240, 95, "backlog", "Баг"),
            Note(NewId(), "Критичный баг", "Высокий приоритет.", 1264, 235, "inprogress", "Баг", new[] { "important" }),

            // На холсте
            Note(NewId(), "Быстрая заметка", "Мысль прямо на доске.", 70, 500, "inprogress", "Заметка"),
            TomeCard(NewId(), "Док / спека", "Двойной клик — открыть", 310, 500, "Док", "backlog"),
        });
    }

    // ---------------------------------------------------------------- student (reworked)
    private static void FillStudent(Board b)
    {
        b.Statuses = new()
        {
            St(StatusConstants.Todo, "К изучению", StatusConstants.TodoColor),
            St("inprogress", "В процессе", StatusConstants.InProgressColor),
            St(StatusConstants.Review, "Повторение", StatusConstants.ReviewColor),
            St(StatusConstants.Done, "Сдано", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Лекции", 40, 40, 380, 380, "#4dabf7", "rgba(77,171,247,.08)"),
            Note(NewId(), "Лекция 1", "Тема и ключевые тезисы.", 70, 95, "inprogress", "Лекция"),
            TomeCard(NewId(), "Конспект", "Двойной клик — открыть", 94, 235, "Лекция", "inprogress"),
            LinkCard(NewId(), "Материалы курса", "https://example.com", 220, 95, "Лекция"),

            Frame(NewId(), "Домашка", 450, 40, 380, 380, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "ДЗ #1", "Задание и дедлайн.", 480, 95, StatusConstants.Todo, "ДЗ", null, null, "2026-11-05"),
            Note(NewId(), "ДЗ #2", "В работе.", 504, 235, "inprogress", "ДЗ"),

            Frame(NewId(), "Экзамены", 860, 40, 360, 380, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Экзамен: предмет", "Дата и формат.", 890, 95, StatusConstants.Todo, "Экзамен", null, null, "2026-12-01"),
            Note(NewId(), "Темы к повторению", "Список тем.", 914, 235, StatusConstants.Review, "Экзамен"),

            Frame(NewId(), "Проекты", 40, 450, 520, 300, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Проект / курсовая", "Цель и этапы.", 70, 505, "inprogress", "Проект"),
            Paragraph(NewId(), "План работ", "Шаги и сроки.", 310, 505, 220, 200, "Проект", "inprogress"),
            LinkCard(NewId(), "Репозиторий / ресурс", "https://example.com", 70, 645, "Проект"),

            // На холсте
            Note(NewId(), "Важно сегодня", "Приоритет на день.", 600, 480, StatusConstants.Todo, "Фокус", new[] { "important" }),
            Note(NewId(), "Идея", "Свободная заметка.", 840, 480, StatusConstants.Todo, "Заметка"),
        });
    }

    // ---------------------------------------------------------------- designer (new)
    private static void FillDesigner(Board b)
    {
        b.Statuses = new()
        {
            St("idea", "Идея", "#8b5cf6"),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Review, "Фидбек", StatusConstants.ReviewColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Референсы", 40, 40, 380, 360, "#b197fc", "rgba(177,151,252,.08)"),
            LinkCard(NewId(), "Референс UI 1", "https://example.com", 70, 95, "Референс"),
            LinkCard(NewId(), "Референс UI 2", "https://example.com", 250, 95, "Референс"),
            Note(NewId(), "Паттерны / заметки", "Что взять на вооружение.", 70, 225, "idea", "Референс"),

            Frame(NewId(), "Wireframes", 450, 40, 400, 360, "#4dabf7", "rgba(77,171,247,.08)"),
            Note(NewId(), "Экран / flow A", "Структура и навигация.", 480, 95, "inprogress", "Wireframe"),
            Note(NewId(), "Экран B", "Идея/набросок.", 504, 235, "idea", "Wireframe"),
            Paragraph(NewId(), "Структура / UX", "Логика переходов и состояний.", 700, 95, 120, 240, "UX", "inprogress"),

            Frame(NewId(), "UI Kit", 880, 40, 380, 360, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Цвета / типографика", "Токены и стили.", 910, 95, "inprogress", "UI Kit"),
            Note(NewId(), "Компоненты", "Кнопки, поля, карточки.", 934, 235, "inprogress", "UI Kit"),
            TomeCard(NewId(), "Гайдлайн", "Двойной клик — открыть", 910, 310, "UI Kit", "idea"),

            Frame(NewId(), "Фидбек", 40, 430, 520, 300, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Комментарий #1", "Правка от ревью.", 70, 485, StatusConstants.Review, "Фидбек"),
            Note(NewId(), "Правка #2", "Что уточнить.", 310, 485, StatusConstants.Review, "Фидбек"),
            Paragraph(NewId(), "Итоги ревью", "Сводка и приоритеты.", 70, 615, 440, 90, "Фидбек", "review"),

            // На холсте
            Note(NewId(), "Идея", "Быстрая мысль на доске.", 600, 460, "idea", "Заметка"),
            LinkCard(NewId(), "Инспирация", "https://example.com", 840, 460, "Референс"),
        });
    }

    // ---------------------------------------------------------------- musician (reworked, was music)
    private static void FillMusician(Board b)
    {
        b.Statuses = new()
        {
            St("idea", "Идея", "#8b5cf6"),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St("mix", "Сведение", "#f59e0b"),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Треки в работе", 40, 40, 420, 360, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Трек #1", "Статус и задачи.", 70, 95, "inprogress", "Трек"),
            Note(NewId(), "Трек #2", "Идея/набросок.", 94, 235, "idea", "Трек"),
            Note(NewId(), "Аранжировка", "Партии и структура.", 310, 95, "inprogress", "Трек"),

            Frame(NewId(), "Тексты песен", 490, 40, 420, 360, "#f783ac", "rgba(247,131,172,.08)"),
            TomeCard(NewId(), "Текст песни", "Двойной клик — открыть", 520, 95, "Текст", "inprogress"),
            Paragraph(NewId(), "Куплет / припев", "Черновик текста.", 520, 240, 340, 130, "Текст", "inprogress"),

            Frame(NewId(), "Идеи битов", 940, 40, 360, 360, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Идея ритма", "Грув и настроение.", 970, 95, "idea", "Бит"),
            LinkCard(NewId(), "Референс / сэмпл", "https://example.com", 994, 235, "Бит"),
            Note(NewId(), "BPM / тональность", "Параметры трека.", 970, 320, "idea", "Бит"),

            Frame(NewId(), "Релизы", 40, 430, 520, 300, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Сингл / EP", "Что выпускаем.", 70, 485, "mix", "Релиз"),
            Note(NewId(), "Дата релиза", "План и дедлайн.", 310, 485, "inprogress", "Релиз", null, null, "2026-12-15"),
            Paragraph(NewId(), "Чек-лист релиза", "Обложка, дистрибуция, промо.", 70, 615, 440, 90, "Релиз", "inprogress"),

            // На холсте
            Note(NewId(), "Мелодия / набросок", "Идея прямо на доске.", 600, 460, "idea", "Идея"),
            LinkCard(NewId(), "Вдохновение", "https://example.com", 840, 460, "Референс"),
        });
    }

    // ---------------------------------------------------------------- manager (new)
    private static void FillManager(Board b)
    {
        b.Statuses = new()
        {
            St(StatusConstants.Todo, "К выполнению", StatusConstants.TodoColor),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Review, "На проверке", StatusConstants.ReviewColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Спринты", 40, 40, 420, 360, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Спринт N: цель", "Цель и объём.", 70, 95, "inprogress", "Спринт"),
            Paragraph(NewId(), "Бэклог спринта", "Ключевые задачи спринта.", 94, 235, 320, 130, "Спринт", "inprogress"),

            Frame(NewId(), "Задачи на сегодня", 490, 40, 360, 360, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Задача 1", "Приоритет на сегодня.", 520, 95, StatusConstants.Todo, "Сегодня"),
            Note(NewId(), "Задача 2", "В работе.", 544, 235, "inprogress", "Сегодня"),
            Note(NewId(), "Срочно", "Требует внимания.", 568, 320, "inprogress", "Сегодня", new[] { "important" }),

            Frame(NewId(), "Встречи", 880, 40, 400, 360, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Встреча / 1:1", "Время и участники.", 910, 95, StatusConstants.Todo, "Встреча", null, null, "2026-11-02"),
            Paragraph(NewId(), "Повестка", "Вопросы к обсуждению.", 934, 225, 300, 130, "Встреча", "todo"),
            LinkCard(NewId(), "Ссылка / док", "https://example.com", 910, 310, "Встреча"),

            Frame(NewId(), "Отчеты", 40, 430, 520, 300, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Статус-отчёт", "Краткий апдейт.", 70, 485, "inprogress", "Отчёт"),
            TomeCard(NewId(), "Отчёт / итоги", "Двойной клик — открыть", 310, 485, "Отчёт", "review"),
            Paragraph(NewId(), "Метрики / выводы", "Результаты и выводы.", 70, 615, 440, 90, "Отчёт", "done"),

            // На холсте
            Note(NewId(), "Фокус дня", "Главный приоритет.", 600, 460, "inprogress", "Фокус", new[] { "important" }),
            Note(NewId(), "Напоминание", "Свободная заметка.", 840, 460, StatusConstants.Todo, "Заметка"),
        });
    }

    // ---------------------------------------------------------------- existing templates (kept)

    private static void FillGameDev(Board b)
    {
        b.Statuses = new()
        {
            St("backlog", "Бэклог", "#6b7280"),
            St(StatusConstants.Todo, "В работу", "#3b82f6"),
            St("dev", "В разработке", "#f59e0b"),
            St("test", "Тестирование", "#8b5cf6"),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };
        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Механики", 50, 50, 500, 300, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Двойной прыжок", "Добавить анимацию.", 80, 100, "dev", "Геймплей"),
            Frame(NewId(), "Ассеты", 600, 50, 400, 300, "#51cf66", "rgba(81,207,102,.06)"),
            ImageCard(NewId(), "Спрайт", 630, 100, 200, 150, "Графика"),
            Frame(NewId(), "Баги", 50, 400, 950, 200, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Краш", "NullReference.", 80, 450, "test", "Критический", new[] { "important" }, "#FF6B6B66"),
            Note(NewId(), "Идея фичи", "Быстрая заметка прямо на доске.", 1040, 80, "backlog", "Идея", null, "#60A5FA66"),
            Note(NewId(), "Напоминание", "Свободная карточка вне папок.", 1040, 260, StatusConstants.Todo, "Задача", null, "#FBBF2466"),
        });
    }

    private static void FillCrypto(Board b)
    {
        b.Statuses = new() { St("watch", "План", "#6b7280"), St("research", "Анализ", "#3b82f6"), St("buy", "Актив", "#10b981"), St("sell", "Закрыто", "#ef4444") };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Основное", 50, 50, 500, 350, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Бюджет", "Распределение доходов.", 80, 100, "buy", "Бюджет"),
            Frame(NewId(), "Инвестиции", 600, 50, 500, 350, "#f783ac", "rgba(247,131,172,.08)"),
            Note(NewId(), "Акции", "Долгосрочный портфель.", 630, 100, "watch", "Инвестиции"),
            Note(NewId(), "Идея", "Мысль/наблюдение прямо на холсте.", 80, 440, "research", "Заметка", null, "#60A5FA66"),
            Note(NewId(), "Цель", "Короткая цель вне папок.", 360, 440, "watch", "Цель", null, "#34D39966"),
        });
    }

    private static void FillEvent(Board b)
    {
        b.Statuses = new() { St("idea", "Идея", "#6b7280"), St("approved", "Согласовано", "#3b82f6"), St("booked", "Забронировано", "#8b5cf6"), St(StatusConstants.Done, "Готово", StatusConstants.DoneColor) };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Место", 50, 50, 350, 300, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Зал", "Вместимость 50.", 80, 100, "booked", "Место", new[] { "done" }),
            Frame(NewId(), "Гости", 450, 50, 400, 400, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Список А", "Семья.", 480, 100, "idea", "Гости"),
            Note(NewId(), "Напоминание", "Важная деталь прямо на доске.", 80, 390, "idea", "Важно", new[] { "important" }, "#FBBF2466"),
            Note(NewId(), "Идея", "Свободная заметка вне папок.", 360, 390, "idea", "Заметка", null, "#F472B666"),
        });
    }

    private static void FillHr(Board b)
    {
        b.Statuses = new() { St("apply", "Отклик", "#6b7280"), St("interview", "Интервью", "#3b82f6"), St("offer", "Оффер", "#f59e0b"), St("hired", "Нанят", "#10b981") };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Frontend", 50, 50, 500, 350, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Иван", "React, 3 года.", 80, 100, "interview", "JS"),
            Note(NewId(), "Заметка по найму", "Быстрая мысль прямо на холсте.", 590, 80, "apply", "Заметка", null, "#60A5FA66"),
            Note(NewId(), "Фокус недели", "Приоритет вне папок.", 590, 260, "interview", "Приоритет", new[] { "important" }, "#34D39966"),
        });
    }

    private static void FillRenovation(Board b)
    {
        b.Statuses = new() { St("plan", "План", "#6b7280"), St("buy", "Купить", "#f59e0b"), St("work", "В работе", "#3b82f6"), St(StatusConstants.Done, "Готово", StatusConstants.DoneColor) };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Гостиная", 50, 50, 400, 400, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Краска", "Белый матовый.", 80, 100, "buy", "Материалы"),
            Note(NewId(), "Покупки", "Список/идея прямо на доске.", 490, 80, "plan", "Список", null, "#FBBF2466"),
            Note(NewId(), "Замер", "Напоминание вне папок.", 490, 260, "plan", "Задача", null, "#A78BFA66"),
        });
    }

    private static void FillRecipe(Board b)
    {
        b.Statuses = new() { St("ing", "Ингредиенты", "#6b7280"), St("prep", "Подготовка", "#3b82f6"), St("cook", "Готовка", "#f59e0b"), St(StatusConstants.Done, "Готово", StatusConstants.DoneColor) };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Блюдо", 50, 50, 600, 450, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Ингредиент 1", "200 грамм.", 80, 100, "ing", "Ингредиент"),
            Paragraph(NewId(), "Шаги", "1. Варим. 2. Жарим.", 340, 280, 240, 160, "Шаги", "cook"),
            Note(NewId(), "Идея подачи", "Заметка прямо на холсте.", 690, 80, "prep", "Идея", null, "#34D39966"),
            Note(NewId(), "Покупки", "Что докупить — вне папок.", 690, 260, "ing", "Список", null, "#60A5FA66"),
        });
    }

    private static void FillDnd(Board b)
    {
        b.Statuses = new() { St("backlog", "Бэклог", "#6b7280"), St("prep", "Подготовка", "#3b82f6"), St("played", "Канон", "#10b981") };
        b.Items.AddRange(new[] {
            Frame(NewId(), "NPC", 50, 50, 400, 400, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Бармен", "Знает слухи.", 80, 100, "prep", "NPC"),
            Frame(NewId(), "Квесты", 500, 50, 600, 400, "#ffd43b", "rgba(255,212,59,.08)"),
            Note(NewId(), "Квест 1", "Награда: 50 золотых.", 530, 100, "backlog", "Квест", new[] { "question" }),
            Note(NewId(), "Сюжетный крючок", "Идея сцены прямо на холсте.", 80, 490, "prep", "Идея", null, "#F472B666"),
            Note(NewId(), "Лут/заметка", "Свободная карточка вне папок.", 360, 490, "backlog", "Заметка", null, "#60A5FA66"),
        });
    }

    private static void FillTravel(Board b)
    {
        b.Statuses = new() { St("idea", "Хочу", "#6b7280"), St("booked", "Забронировано", "#3b82f6"), St("visited", "Посещено", "#10b981") };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Токио", 50, 50, 400, 400, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Билеты", "Купить до конца месяца.", 80, 100, "booked", "Транспорт", new[] { "important" }, "#FFD43B66"),
            LinkCard(NewId(), "Отель", "https://booking.com", 80, 280, "Жилье"),
            Note(NewId(), "Место для визита", "Идея прямо на холсте.", 490, 80, "idea", "Место", null, "#60A5FA66"),
            Note(NewId(), "Чек-лист", "Что взять — вне папок.", 490, 260, "idea", "Список", null, "#34D39966"),
        });
    }

    private static void FillFitness(Board b)
    {
        b.Statuses = new() { St("plan", "План", "#6b7280"), St("active", "Активно", "#3b82f6"), St(StatusConstants.Done, "Достигнуто", StatusConstants.DoneColor) };
        b.Items.AddRange(new[] {
            Frame(NewId(), "Тренировки", 50, 50, 400, 400, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Понедельник", "Грудь, трицепс.", 80, 100, "active", "Спортзал"),
            Note(NewId(), "Питание", "Белок 150г.", 80, 280, "plan", "Еда"),
            Note(NewId(), "Цель", "Мотивация/цель прямо на холсте.", 490, 80, "plan", "Цель", new[] { "important" }, "#FBBF2466"),
            Note(NewId(), "Заметка", "Свободная карточка вне папок.", 490, 260, "active", "Заметка", null, "#60A5FA66"),
        });
    }

    private static void FillGoals(Board b)
    {
        b.Statuses = new() { St("idea", "Идея", "#6b7280"), St("progress", "В процессе", "#3b82f6"), St(StatusConstants.Done, "Выполнено", StatusConstants.DoneColor) };
        b.Items.AddRange(new[] {
            Frame(NewId(), "2026", 50, 50, 400, 400, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Прочитать 12 книг", "Одна книга в месяц.", 80, 100, "progress", "Чтение", null, "#4DABF766"),
            Note(NewId(), "Выучить Python", "До уровня Middle.", 80, 280, "idea", "Учеба"),
            Note(NewId(), "Фокус", "Главный приоритет прямо на холсте.", 490, 80, "progress", "Фокус", new[] { "important" }, "#34D39966"),
            Note(NewId(), "Идея", "Свободная карточка вне папок.", 490, 260, "idea", "Идея", null, "#A78BFA66"),
        });
    }

    // ---------------------------------------------------------------- default
    private static void FillDefault(Board b)
    {
        b.Statuses = new()
        {
            St(StatusConstants.Todo, "К выполнению", StatusConstants.TodoColor),
            St("inprogress", "В работе", StatusConstants.InProgressColor),
            St(StatusConstants.Done, "Готово", StatusConstants.DoneColor),
        };
        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Область", 40, 40, 400, 320, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Заметка", "Создайте свою первую карточку.", 70, 95, StatusConstants.Todo, "Заметка"),
            Note(NewId(), "В работе", "Пример карточки со статусом.", 94, 235, "inprogress", "Задача"),

            // На холсте
            Note(NewId(), "Идея на холсте", "Карточка прямо на доске — вне зон.", 480, 80, StatusConstants.Todo, "Идея", null, "#60A5FA66"),
            TomeCard(NewId(), "Новый том", "Двойной клик — открыть редактор", 480, 240, "Том", "todo"),
        });
    }
}


