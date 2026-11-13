using System.Text.Json;
using CheckLore.Core.Models;

namespace CheckLore.Core.Services;

/// <summary>
/// Шаблоны досок, перенесённые из Electron main.js (board:create).
/// Сохраняем те же карточки, цвета, статусы и связи, чтобы новая доска
/// выглядела в C#-версии так же, как в 1.0.3.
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
            case "writer": FillWriter(b); break;
            case "smm":
            case "marketing": FillSmm(b); break;
            case "artist":
            case "photo": FillArtist(b); break;
            case "gamedev": FillGameDev(b); break;
            case "student":
            case "science": FillStudent(b); break;
            case "crypto":
            case "finance": FillCrypto(b); break;
            case "event":
            case "wedding": FillEvent(b); break;
            case "hr": FillHr(b); break;
            case "renovation": FillRenovation(b); break;
            case "recipe": FillRecipe(b); break;
            case "dnd":
            case "world": FillDnd(b); break;
            case "music":
            case "video": FillMusic(b); break;
            case "travel": FillTravel(b); break;
            case "fitness": FillFitness(b); break;
            case "goals": FillGoals(b); break;
            case "startup": FillStartup(b); break;
            default: FillDefault(b); break;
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
            X = x,
            Y = y,
            W = w,
            H = h,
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
            Id = id,
            Type = "note",
            X = x,
            Y = y,
            W = 240,
            H = 160,
            Title = title,
            Content = content,
            Status = status,
            Tag = tag,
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
            Id = id,
            Type = "paragraph",
            X = x,
            Y = y,
            W = w,
            H = h,
            Title = title,
            Content = content,
            Tag = tag,
            Status = status,
            CreatedAt = Now(),
            AutoSize = true,
        };
    }

    private static CardItem LinkCard(string id, string title, string url,
                                     double x, double y, string? tag)
    {
        return new CardItem
        {
            Id = id,
            Type = "link",
            X = x,
            Y = y,
            W = 220,
            H = 100,
            Title = title,
            Url = url,
            Tag = tag,
            CreatedAt = Now(),
            AutoSize = true,
        };
    }

    private static CardItem ImageCard(string id, string title, double x, double y,
                                      double w, double h, string? tag)
    {
        return new CardItem
        {
            Id = id,
            Type = "image",
            X = x,
            Y = y,
            W = w,
            H = h,
            Src = "",
            Title = title,
            Tag = tag,
            CreatedAt = Now(),
            AutoSize = false,
        };
    }

    private static CardItem TomeCard(string id, string title, string preview,
                                     double x, double y, string? tag)
    {
        return new CardItem
        {
            Id = id,
            Type = "tome",
            X = x,
            Y = y,
            W = 260,
            H = 150,
            Title = title,
            Preview = preview,
            FilePath = "",
            TomeType = "markdown",
            Tag = tag,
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
            St("idea",  "Идея",      "#8b5cf6"),
            St("draft", "Черновик",  "#3b82f6"),
            St("edit",  "Редактура", "#f97316"),
            St("final", "Финал",     "#16a34a"),
        };

        var idWorld = NewId(); var idChar = NewId(); var idPlot = NewId();
        var idHero = NewId(); var idAnti = NewId(); var idCh1 = NewId(); var idCh2 = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idWorld, "Мир", 50, 50, 400, 550, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Локация: Город", "Столица империи, центр торговли.", 80, 100,
                 "draft", "Мир", new[] { "important" }, "#4DABF766"),
            LinkCard(NewId(), "Карта мира", "https://example.com", 80, 280, "Референс"),
            Paragraph(NewId(), "Фракции", "Гильдия воров, Королевская стража, Культ Тени.",
                      80, 400, 320, 180, "Мир"),

            Frame(idChar, "Персонажи", 500, 50, 400, 500, "#51cf66", "rgba(81,207,102,.06)"),
            Note(idHero, "Главный герой", "Молодой маг, ищущий правду о прошлом.", 530, 100,
                 "draft", "Персонаж", new[] { "done" }, "#51CF6666"),
            Note(idAnti, "Антагонист", "Лидер культа, манипулятор.", 530, 280,
                 "idea", "Персонаж", Array.Empty<string>(), "#FF6B6B66"),
            TomeCard(NewId(), "Досье героя", "Двойной клик для чтения", 530, 460, "Лор"),

            Frame(idPlot, "Сюжет", 950, 50, 500, 550, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(idCh1, "Глава 1: Начало", "Герой находит странный артефакт.", 980, 100,
                 "draft", "Глава", new[] { "important" }, "#FFD43B66", "2026-11-01"),
            Note(idCh2, "Глава 2: Погоня", "Культ узнает о находке.", 980, 280,
                 "idea", "Глава", Array.Empty<string>(), "#FFA94D66"),
            Paragraph(NewId(), "Завязка", "Мирная жизнь рушится в один миг...",
                      1240, 100, 320, 200, "Текст"),
        });

        b.Links.AddRange(new[]
        {
            Link(idHero, idAnti),
            Link(idHero, idCh1),
            Link(idCh1, idCh2),
        });
    }

    // ---------------------------------------------------------------- smm

    private static void FillSmm(Board b)
    {
        b.Statuses = new()
        {
            St("idea",    "Идея",        "#ec4899"),
            St("text",    "Текст",       "#3b82f6", "Написание текста"),
            St("design",  "Дизайн",      "#eab308"),
            St("publish", "Публикация",  "#16a34a", "Опубликовано"),
        };

        var idCal = NewId(); var idIdeas = NewId(); var idPost1 = NewId(); var idRef = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idCal, "Контент-план", 50, 50, 600, 450, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(idPost1, "Пост: Релиз", "Анонс новой версии продукта.", 80, 100,
                 "text", "Пост", new[] { "important" }, "#F783AC66", "2026-10-25"),
            Note(NewId(), "Сторис: Утро", "Показать рабочий процесс.", 340, 100,
                 "design", "Сторис", Array.Empty<string>(), "#38D9A966"),
            LinkCard(idRef, "Референс", "https://example.com", 80, 280, "Референс"),

            Frame(idIdeas, "Идеи", 700, 50, 400, 450, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Мем про кота", "Смешная картинка.", 730, 100,
                 "idea", "Идея", new[] { "question" }),
        });

        b.Links.Add(Link(idPost1, idRef));
    }

    // ---------------------------------------------------------------- artist

    private static void FillArtist(Board b)
    {
        b.Statuses = new()
        {
            St("sketch",  "Скетч", "#6b7280"),
            St("lineart", "Лайн",  "#3b82f6", "Лайн-арт"),
            St("color",   "Цвет",  "#f97316"),
            St("final",   "Финал", "#16a34a"),
        };

        var idChar = NewId(); var idRefs = NewId(); var idStages = NewId();
        var idSketch = NewId(); var idLine = NewId(); var idColor = NewId(); var idFinal = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idChar, "Проект 1", 50, 50, 400, 500, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Композиция", "Пропорции, поза.", 80, 100,
                 "sketch", "Идея", Array.Empty<string>()),

            Frame(idRefs, "Референсы", 500, 50, 400, 400, "#b197fc", "rgba(177,151,252,.08)"),
            LinkCard(NewId(), "Позы", "https://example.com", 530, 100, "Референс"),

            Frame(idStages, "Этапы работы", 50, 600, 1000, 400, "#51cf66", "rgba(81,207,102,.06)"),
            Note(idSketch, "Скетч", "Поиск формы.", 80, 650, "sketch", "Этап", Array.Empty<string>()),
            Note(idLine, "Лайн", "Обводка.", 320, 650, "lineart", "Этап", Array.Empty<string>()),
            Note(idColor, "Цвет", "Заливка.", 560, 650, "color", "Этап", Array.Empty<string>()),
            Note(idFinal, "Финал", "Штрихи.", 800, 650, "final", "Этап", new[] { "done" }, "#51CF6666"),
        });

        b.Links.AddRange(new[]
        {
            Link(idSketch, idLine),
            Link(idLine, idColor),
            Link(idColor, idFinal),
        });
    }

    // ---------------------------------------------------------------- gamedev

    private static void FillGameDev(Board b)
    {
        b.Statuses = new()
        {
            St("backlog", "Бэклог",         "#6b7280"),
            St("todo",    "В работу",       "#3b82f6"),
            St("dev",     "В разработке",   "#f59e0b"),
            St("test",    "Тестирование",   "#8b5cf6"),
            St("done",    "Готово",         "#10b981"),
        };

        var idMech = NewId(); var idArt = NewId(); var idBug = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idMech, "Механики", 50, 50, 500, 300, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Двойной прыжок", "Добавить анимацию.", 80, 100,
                 "dev", "Геймплей", Array.Empty<string>()),

            Frame(idArt, "Ассеты", 600, 50, 400, 300, "#51cf66", "rgba(81,207,102,.06)"),
            ImageCard(NewId(), "Спрайт", 630, 100, 200, 150, "Графика"),

            Frame(idBug, "Баги", 50, 400, 950, 200, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Краш", "NullReference.", 80, 450,
                 "test", "Критический", new[] { "important" }, "#FF6B6B66"),
        });
    }

    // ---------------------------------------------------------------- student

    private static void FillStudent(Board b)
    {
        b.Statuses = new()
        {
            St("plan",   "Запланировано", "#6b7280"),
            St("read",   "Изучаю",        "#3b82f6"),
            St("hw",     "Практика",      "#f59e0b"),
            St("passed", "Сдано",         "#10b981"),
        };

        var idSem = NewId(); var idExtra = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idSem, "Тема 1", 50, 50, 600, 400, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Теория", "Глава 3.", 80, 100,
                 "read", "Учеба", Array.Empty<string>()),
            Note(NewId(), "Эссе", "Промышленная революция.", 340, 100,
                 "hw", "Работа", new[] { "important" }, "#FFD43B66", "2026-10-28"),

            Frame(idExtra, "Дополнительно", 700, 50, 300, 300, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Курс", "Модуль 4.", 730, 100,
                 "plan", "Программирование", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- crypto

    private static void FillCrypto(Board b)
    {
        b.Statuses = new()
        {
            St("watch",    "План",   "#6b7280"),
            St("research", "Анализ", "#3b82f6"),
            St("buy",      "Актив",  "#10b981"),
            St("sell",     "Закрыто","#ef4444"),
        };

        var idTop = NewId(); var idAlts = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idTop, "Основное", 50, 50, 500, 350, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Бюджет", "Распределение доходов.", 80, 100,
                 "buy", "Бюджет", Array.Empty<string>()),

            Frame(idAlts, "Инвестиции", 600, 50, 500, 350, "#f783ac", "rgba(247,131,172,.08)"),
            Note(NewId(), "Акции", "Долгосрочный портфель.", 630, 100,
                 "watch", "Инвестиции", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- event

    private static void FillEvent(Board b)
    {
        b.Statuses = new()
        {
            St("idea",     "Идея",          "#6b7280"),
            St("approved", "Согласовано",   "#3b82f6"),
            St("booked",   "Забронировано", "#8b5cf6"),
            St("done",     "Готово",        "#10b981"),
        };

        var idVenue = NewId(); var idGuests = NewId();

        b.Items.AddRange(new[]
        {
            Frame(idVenue, "Место", 50, 50, 350, 300, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Зал", "Вместимость 50.", 80, 100,
                 "booked", "Место", new[] { "done" }),

            Frame(idGuests, "Гости", 450, 50, 400, 400, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Список А", "Семья.", 480, 100,
                 "idea", "Гости", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- hr

    private static void FillHr(Board b)
    {
        b.Statuses = new()
        {
            St("apply",     "Отклик",   "#6b7280"),
            St("interview", "Интервью", "#3b82f6"),
            St("offer",     "Оффер",    "#f59e0b"),
            St("hired",     "Нанят",    "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Frontend", 50, 50, 500, 350, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Иван", "React, 3 года.", 80, 100,
                 "interview", "JS", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- renovation

    private static void FillRenovation(Board b)
    {
        b.Statuses = new()
        {
            St("plan", "План",      "#6b7280"),
            St("buy",  "Купить",    "#f59e0b"),
            St("work", "В работе",  "#3b82f6"),
            St("done", "Готово",    "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Гостиная", 50, 50, 400, 400, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Краска", "Белый матовый.", 80, 100,
                 "buy", "Материалы", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- recipe

    private static void FillRecipe(Board b)
    {
        b.Statuses = new()
        {
            St("ing",  "Ингредиенты", "#6b7280"),
            St("prep", "Подготовка",  "#3b82f6"),
            St("cook", "Готовка",     "#f59e0b"),
            St("done", "Готово",      "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Блюдо", 50, 50, 600, 450, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(NewId(), "Ингредиент 1", "200 грамм.", 80, 100,
                 "ing", "Ингредиент", Array.Empty<string>()),
            Paragraph(NewId(), "Шаги", "1. Варим. 2. Жарим.", 340, 280, 240, 160,
                      "Шаги", "cook"),
        });
    }

    // ---------------------------------------------------------------- dnd

    private static void FillDnd(Board b)
    {
        b.Statuses = new()
        {
            St("backlog", "Бэклог",       "#6b7280"),
            St("prep",    "Подготовка",   "#3b82f6"),
            St("played",  "Канон",        "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "NPC", 50, 50, 400, 400, "#b197fc", "rgba(177,151,252,.08)"),
            Note(NewId(), "Бармен", "Знает слухи.", 80, 100,
                 "prep", "NPC", Array.Empty<string>()),

            Frame(NewId(), "Квесты", 500, 50, 600, 400, "#ffd43b", "rgba(255,212,59,.08)"),
            Note(NewId(), "Квест 1", "Награда: 50 золотых.", 530, 100,
                 "backlog", "Квест", new[] { "question" }),
        });
    }

    // ---------------------------------------------------------------- music

    private static void FillMusic(Board b)
    {
        b.Statuses = new()
        {
            St("idea",   "Идея",      "#6b7280"),
            St("script", "Сценарий",  "#3b82f6"),
            St("mix",    "Монтаж",    "#f59e0b"),
            St("master", "Релиз",     "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Проект 1", 50, 50, 500, 400, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Текст", "Записать вокал.", 80, 100,
                 "script", "Текст", Array.Empty<string>()),

            Frame(NewId(), "Референсы", 600, 50, 300, 300, "#b197fc", "rgba(177,151,252,.08)"),
            LinkCard(NewId(), "Референс", "https://example.com", 630, 100, "Музыка"),
        });
    }

    // ---------------------------------------------------------------- travel

    private static void FillTravel(Board b)
    {
        b.Statuses = new()
        {
            St("idea",    "Хочу",           "#6b7280"),
            St("booked",  "Забронировано",  "#3b82f6"),
            St("visited", "Посещено",       "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Токио", 50, 50, 400, 400, "#ff6b6b", "rgba(255,107,107,.06)"),
            Note(NewId(), "Билеты", "Купить до конца месяца.", 80, 100,
                 "booked", "Транспорт", new[] { "important" }, "#FFD43B66"),
            LinkCard(NewId(), "Отель", "https://booking.com", 80, 280, "Жилье"),
        });
    }

    // ---------------------------------------------------------------- fitness

    private static void FillFitness(Board b)
    {
        b.Statuses = new()
        {
            St("plan",   "План",       "#6b7280"),
            St("active", "Активно",    "#3b82f6"),
            St("done",   "Достигнуто", "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Тренировки", 50, 50, 400, 400, "#51cf66", "rgba(81,207,102,.06)"),
            Note(NewId(), "Понедельник", "Грудь, трицепс.", 80, 100,
                 "active", "Спортзал", Array.Empty<string>()),
            Note(NewId(), "Питание", "Белок 150г.", 80, 280,
                 "plan", "Еда", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- goals

    private static void FillGoals(Board b)
    {
        b.Statuses = new()
        {
            St("idea",     "Идея",        "#6b7280"),
            St("progress", "В процессе",  "#3b82f6"),
            St("done",     "Выполнено",   "#10b981"),
        };

        b.Items.AddRange(new[]
        {
            Frame(NewId(), "2026", 50, 50, 400, 400, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(NewId(), "Прочитать 12 книг", "Одна книга в месяц.", 80, 100,
                 "progress", "Чтение", Array.Empty<string>(), "#4DABF766"),
            Note(NewId(), "Выучить Python", "До уровня Middle.", 80, 280,
                 "idea", "Учеба", Array.Empty<string>()),
        });
    }

    // ---------------------------------------------------------------- startup

    private static void FillStartup(Board b)
    {
        b.Statuses = new()
        {
            St("idea",   "Идея",     "#8b5cf6"),
            St("mvp",    "MVP",      "#3b82f6"),
            St("launch", "Запуск",   "#f59e0b"),
            St("growth", "Рост",     "#10b981"),
            St("paused", "На паузе", "#6b7280"),
        };

        var idProduct = NewId(); var idMarket = NewId(); var idTeam = NewId();
        var idFinance = NewId(); var idRoadmap = NewId(); var idPersona = NewId();
        var idProblem = NewId(); var idSolution = NewId(); var idTeamCard = NewId();
        var idHire = NewId(); var idBudget = NewId(); var idRunway = NewId();
        var idPitch = NewId();

        b.Items.AddRange(new[]
        {
            // Продукт
            Frame(idProduct, "Продукт", 50, 50, 420, 560, "#4c8dff", "rgba(76,141,255,.06)"),
            Note(idProblem, "Проблема", "Какую боль решаем? Для кого?", 80, 100,
                 "idea", "Discovery", new[] { "important" }, "#FF6B6B66"),
            Note(idSolution, "Решение", "Ключевая ценность продукта в одном предложении.", 80, 280,
                 "idea", "Product", Array.Empty<string>()),
            Note(idPersona, "Целевая аудитория", "Кто наш пользователь, где его искать.", 80, 460,
                 "idea", "Marketing", Array.Empty<string>()),

            // Рынок
            Frame(idMarket, "Рынок", 500, 50, 420, 400, "#f783ac", "rgba(247,131,172,.08)"),
            Paragraph(idRoadmap, "Конкуренты", "2-3 прямых конкурента, их сильные и слабые стороны.",
                      530, 100, 320, 200, "Research"),
            LinkCard(NewId(), "TAM / SAM / SOM", "https://example.com/market-size", 530, 320, "Research"),

            // Команда
            Frame(idTeam, "Команда", 500, 480, 420, 380, "#51cf66", "rgba(81,207,102,.06)"),
            Note(idTeamCard, "Основатель", "Роль, зона ответственности.", 530, 530,
                 "mvp", "Team", Array.Empty<string>()),
            Note(idHire, "Первые наймы", "Кого берём в первую очередь и почему.", 530, 690,
                 "idea", "Hiring", new[] { "question" }),

            // Финансы
            Frame(idFinance, "Финансы", 950, 50, 420, 380, "#ffa94d", "rgba(255,169,77,.08)"),
            Note(idBudget, "Бюджет на запуск", "Сколько нужно, на что, откуда.", 980, 100,
                 "idea", "Finance", new[] { "important" }),
            Note(idRunway, "Runway", "На сколько месяцев хватает денег при текущем расходе.", 980, 260,
                 "idea", "Finance", Array.Empty<string>()),

            // Инвесторы
            Frame(NewId(), "Инвесторы", 950, 460, 420, 400, "#b197fc", "rgba(177,151,252,.08)"),
            TomeCard(idPitch, "Pitch Deck", "Двойной клик — открыть редактор питча", 980, 510, "Investors"),
            Note(NewId(), "Список фондов", "Кому отправляем питч, статус ответа.", 980, 690,
                 "idea", "Investors", Array.Empty<string>()),
        });

        b.Links.AddRange(new[]
        {
            Link(idProblem, idSolution),
            Link(idSolution, idPersona),
            Link(idPitch, idBudget),
        });
    }

    // ---------------------------------------------------------------- default

    private static void FillDefault(Board b)
    {
        b.Items.AddRange(new[]
        {
            Frame(NewId(), "Область", 50, 50, 400, 300, "#6b7280", "rgba(107,114,128,.06)"),
            Note(NewId(), "Заметка", "Создайте свою первую карточку.", 80, 100,
                 "todo", null, Array.Empty<string>()),
            TomeCard(NewId(), "Новый том", "Двойной клик — открыть редактор", 80, 280, ""),
        });
    }
}
