using System.Globalization;
using System.Text;
using Application.Interfaces;
using Application.Models;
using Application.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace Adapter.Telegram;

internal sealed class ReceiptService(
    IReceiptRepository receipts, IBasketRepository baskets, BasketService basketService, SyncReceipts sync,
    StatsService? stats = null)
{
    private const int PageSize = 10;

    public const string Help = """
        Привет! Я помогу посмотреть чеки и цены.

        /sync — загрузить чеки
        /receipts — посмотреть чеки
        /receipts 2026-10 sum Север — фильтр по месяцу и магазину, сначала дорогие
        /price кофе — найти товар и посмотреть цены
        /basket — посмотреть корзину и изменить количество
        /basket 2026-10 2026-11 — сравнить два месяца
        /stats 2026-10 — расходы, возвраты и незагруженные детали
        """;

    public static (string Command, string Arguments) ParseCommand(string text, string? botName)
    {
        var parts = text.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return ("", "");

        var command = parts[0].Split('@', 2);
        if (command.Length == 2 && !string.Equals(command[1], botName, StringComparison.OrdinalIgnoreCase))
            return ("", "");

        return (command[0].ToLowerInvariant(), parts.ElementAtOrDefault(1)?.Trim() ?? "");
    }

    public Task HandleAsync(ITelegramBotClient bot, Message message, long userId,
        string command, string arguments, CancellationToken ct) => command switch
        {
            "/start" or "/help" => SendAsync(bot, message.Chat.Id, $"{Help}\n\nВаш Telegram ID: {userId}.", ct),
            "/receipts" => ShowReceiptsAsync(bot, message.Chat.Id, userId, arguments, ct),
            "/price" => SearchAsync(bot, message.Chat.Id, userId, arguments, ct),
            "/basket" => HandleBasketAsync(bot, message.Chat.Id, userId, arguments, ct),
            "/stats" => ShowStatsAsync(bot, message.Chat.Id, userId, arguments, ct),
            _ => Task.CompletedTask
        };

    public async Task SyncAsync(ITelegramBotClient bot, long chatId, long userId, CancellationToken ct)
    {
        await SendAsync(bot, chatId,
            "Загружаю чеки… ФНС отдаёт список по 10 чеков. " +
            "Уже загруженные чеки можно открыть через /receipts.", ct);

        var result = await sync.RunAsync(userId, ct);

        var summary = $"Новых чеков: {result.Added}. Загружено составов: {result.DetailsLoaded}.";
        if (result.DetailsPending > 0)
            summary += $" Не удалось загрузить состав: {result.DetailsPending}. Их можно дозагрузить через /sync.";

        var reason = result.Failure switch
        {
            SourceFailure.NotConnected => "Для этого аккаунта ещё не настроено подключение к ФНС.",
            SourceFailure.SessionExpired => "Сессия ФНС истекла. Войдите снова на сайте и обновите локальную настройку.",
            SourceFailure.Forbidden => "ФНС отклонила доступ. Проверьте сессию на сайте.",
            SourceFailure.RateLimited => "ФНС ограничила частоту запросов. Повторите /sync позже.",
            SourceFailure.Unavailable => "ФНС временно недоступна. Повторите /sync позже.",
            SourceFailure.InvalidResponse => "Часть данных ФНС не удалось прочитать. Проверьте формат ответа.",
            _ => "/receipts — посмотреть чеки."
        };

        var title = result.Failure is null ? "Загрузка завершена." : "Загрузка завершилась с ошибкой.";
        await SendAsync(bot, chatId, $"{title} {summary}\n{reason}", ct);
    }

    public async Task HandleCallbackAsync(ITelegramBotClient bot, long chatId, long userId,
        string data, CancellationToken ct)
    {
        var parts = data.Split(':');
        if (parts.Length < 2 || !Guid.TryParseExact(parts[1], "N", out var id))
            return;

        switch (parts[0])
        {
            case "receipt":
                await ShowReceiptAsync(bot, chatId, userId, id, ct);
                break;
            case "price":
                var page = parts.Length == 3 && TryParsePage(parts[2], out var parsed) ? parsed : 1;
                await ShowPricesAsync(bot, chatId, userId, id, page, ct);
                break;
            case "basket":
                var product = await receipts.FindProductAsync(userId, id, ct);
                if (product is null)
                {
                    await SendAsync(bot, chatId, "Товар не найден. Начните новый поиск через /price.", ct);
                    return;
                }

                var added = await baskets.AddAsync(userId, product, ct);
                await SendAsync(bot, chatId, added
                    ? $"Добавлено: {Label(product.Name)} × 1. Изменить количество можно через /basket."
                    : "Этот товар уже в вашей корзине. Посмотреть её можно через /basket.", ct);
                break;
        }
    }

    private async Task ShowReceiptsAsync(ITelegramBotClient bot, long chatId, long userId,
        string arguments, CancellationToken ct)
    {
        var words = arguments.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var index = 0;
        var page = 1;
        if (index < words.Length && words[index].StartsWith("page=", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParsePage(words[index][5..], out page))
            {
                await SendAsync(bot, chatId, "Укажите номер страницы, например /receipts page=2.", ct);
                return;
            }
            index++;
        }

        DateTime? month = null;
        if (index < words.Length && TryParseMonth(words[index], out var parsed))
        {
            month = parsed;
            index++;
        }

        var sort = ReceiptSort.Newest;
        if (index < words.Length && words[index].Equals("sum", StringComparison.OrdinalIgnoreCase))
        {
            sort = ReceiptSort.HighestTotal;
            index++;
        }

        var filter = new ReceiptFilter(month, month?.AddMonths(1), string.Join(' ', words[index..]), sort);
        var offset = (page - 1) * PageSize;
        var result = await receipts.ListAsync(userId, filter, offset, PageSize + 1, ct);
        if (result.Count == 0)
        {
            await SendAsync(bot, chatId, "Чеков на этой странице нет. Для загрузки воспользуйтесь /sync.", ct);
            return;
        }

        var rows = result.Take(PageSize).Select(receipt => Row(
            $"{receipt.PurchasedAt:dd.MM.yyyy} · {Label(receipt.Merchant, 35)} · {Rubles(receipt.Total)}",
            $"receipt:{receipt.Id:N}")).ToArray();
        var caption = $"Чеки, страница {page}. Нажмите на чек, чтобы открыть его состав.";
        if (result.Count > PageSize)
            caption += $"\nСледующая страница: /receipts page={page + 1} {string.Join(' ', words.Skip(words.Length > 0 && words[0].StartsWith("page=", StringComparison.OrdinalIgnoreCase) ? 1 : 0))}";
        await bot.SendMessage(chatId, Label(caption, 1000, singleLine: false),
            replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: ct);
    }

    private async Task ShowReceiptAsync(ITelegramBotClient bot, long chatId, long userId, Guid id, CancellationToken ct)
    {
        var card = await receipts.FindAsync(userId, id, ct);
        if (card is null)
        {
            await SendAsync(bot, chatId, "Чек не найден.", ct);
            return;
        }

        var receipt = card.Receipt;
        var lines = new List<string>
        {
            $"{receipt.PurchasedAt:dd.MM.yyyy HH:mm} · {Label(receipt.Merchant, 160)}",
            $"Итого: {Rubles(receipt.Total)}"
        };
        if (!receipt.HasDetails)
            lines.Add("Состав ещё не загружен. Повторите /sync.");
        else if (card.Items.Count == 0)
            lines.Add("В чеке нет позиций.");
        else
            lines.AddRange(card.Items.Select(item =>
                $"{Label(item.Name, 200)} · {Number(item.Quantity)} × {Rubles(item.UnitPrice)} = {Rubles(item.LineTotal)}"));
        await SendLinesAsync(bot, chatId, lines, ct);
    }

    private async Task SearchAsync(ITelegramBotClient bot, long chatId, long userId, string query, CancellationToken ct)
    {
        if (query.Length == 0)
        {
            await SendAsync(bot, chatId, "Введите название товара, например /price кофе.", ct);
            return;
        }

        var products = await receipts.SearchProductsAsync(userId, query, ct);
        if (products.Count == 0)
        {
            await SendAsync(bot, chatId, "В ваших чеках подходящих товаров не найдено.", ct);
            return;
        }

        await bot.SendMessage(chatId, "Выберите товар. Если нужного варианта нет, уточните название.",
            replyMarkup: new InlineKeyboardMarkup(products.Select(product =>
                Row(Label(product.Name), $"price:{product.ItemId:N}"))), cancellationToken: ct);
    }

    private async Task ShowPricesAsync(ITelegramBotClient bot, long chatId, long userId, Guid id, int page, CancellationToken ct)
    {
        var product = await receipts.FindProductAsync(userId, id, ct);
        if (product is null)
        {
            await SendAsync(bot, chatId, "Товар не найден. Начните новый поиск через /price.", ct);
            return;
        }

        var prices = await receipts.ReadPricesAsync(userId, [product.ProductKey], null, null, ct);
        var offset = (page - 1) * PageSize;
        var lines = new[] { $"{Label(product.Name, 120)} · цены из покупок, страница {page}" }
            .Concat(prices.Skip(offset).Take(PageSize).Select(price =>
                $"{price.PurchasedAt:dd.MM.yyyy} · {Label(price.Merchant, 100)} · {Number(price.Quantity)} ед. · {Rubles(price.UnitPrice)} / ед."));
        var buttons = new List<InlineKeyboardButton[]> { Row("Добавить в корзину", $"basket:{id:N}") };
        var navigation = new List<InlineKeyboardButton>();
        if (page > 1)
            navigation.Add(InlineKeyboardButton.WithCallbackData("Назад", $"price:{id:N}:{page - 1}"));
        if (prices.Count > offset + PageSize)
            navigation.Add(InlineKeyboardButton.WithCallbackData("Дальше", $"price:{id:N}:{page + 1}"));
        if (navigation.Count > 0)
            buttons.Add(navigation.ToArray());

        await bot.SendMessage(chatId, string.Join('\n', lines),
            replyMarkup: new InlineKeyboardMarkup(buttons), cancellationToken: ct);
    }

    private async Task HandleBasketAsync(ITelegramBotClient bot, long chatId, long userId, string arguments, CancellationToken ct)
    {
        var parts = arguments.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && TryParseMonth(parts[0], out var first) && TryParseMonth(parts[1], out var second))
        {
            await ShowComparisonAsync(bot, chatId, userId, first, second, ct);
            return;
        }

        var basket = await baskets.ListAsync(userId, ct);
        if (parts.Length == 0)
        {
            var lines = basket.Select((item, index) => $"{index + 1}. {Label(item.Name, 180)} × {Number(item.Quantity)}");
            await SendLinesAsync(bot, chatId, new[] { basket.Count == 0 ? "Корзина пока пуста." : "Ваша корзина" }
                .Concat(lines).Append("Добавить товар можно после поиска через /price.\n" +
                    "/basket set 1 2 — изменить количество первой позиции\n" +
                    "/basket remove 1 — удалить первую позицию\n" +
                    "/basket 2026-10 2026-11 — сравнить месяцы"), ct);
            return;
        }

        if (parts.Length >= 2 && int.TryParse(parts[1], out var number) && number > 0 && number <= basket.Count)
        {
            var id = basket[number - 1].Id;
            if (parts is ["set", _, var value] && TryParseQuantity(value, out var quantity))
            {
                await baskets.SetQuantityAsync(userId, id, quantity, ct);
                await SendAsync(bot, chatId, $"Количество обновлено: {Number(quantity)}.", ct);
                return;
            }
            if (parts is ["remove", _])
            {
                await baskets.RemoveAsync(userId, id, ct);
                await SendAsync(bot, chatId, "Товар удалён из корзины.", ct);
                return;
            }
        }

        await SendAsync(bot, chatId, "Проверьте параметры команды. Примеры доступны через /basket.", ct);
    }

    private async Task ShowStatsAsync(ITelegramBotClient bot, long chatId, long userId,
        string arguments, CancellationToken ct)
    {
        if (!TryParseMonth(arguments.Trim(), out var month))
        {
            await SendAsync(bot, chatId, "Укажите месяц в формате /stats 2026-10.", ct);
            return;
        }

        if (stats is null)
        {
            await SendAsync(bot, chatId, "Статистика пока недоступна: настройте хранилище статистики.", ct);
            return;
        }

        var report = await stats.GetAsync(userId, month, month.AddMonths(1), ct);
        var lines = new List<string>
        {
            $"Статистика за {month:yyyy-MM}",
            $"Расходы: {Rubles(report.Net)}",
            $"Покупки: {report.SalesCount} на {Rubles(report.Sales)}",
            $"Возвраты: {report.ReturnsCount} на {Rubles(report.Returns)}",
            $"Зачёты аванса исключены: {report.AdvanceSettlementsCount}."
        };
        if (report.PendingDetailsCount > 0)
            lines.Add($"Детали ещё не загружены: {report.PendingDetailsCount} из {report.ReceiptCount}.");
        await SendLinesAsync(bot, chatId, lines, ct);
    }

    private async Task ShowComparisonAsync(ITelegramBotClient bot, long chatId, long userId,
        DateTime first, DateTime second, CancellationToken ct)
    {
        var comparison = await basketService.CompareAsync(userId, first, second, ct);
        if (comparison.Lines.Count == 0)
        {
            await SendAsync(bot, chatId, "Корзина пуста. Добавьте товар через /price.", ct);
            return;
        }

        var lines = new List<string> { $"Цены вашей корзины: {first:yyyy-MM} → {second:yyyy-MM}" };
        lines.AddRange(comparison.Lines.Select(line =>
            $"{Label(line.Item.Name, 180)} × {Number(line.Item.Quantity)}: {PriceOrMissing(line.BaseUnitPrice)} → {PriceOrMissing(line.CurrentUnitPrice)} за ед."));
        lines.Add($"Сопоставимо товаров: {comparison.MatchedCount} из {comparison.Lines.Count}.");
        if (comparison.MatchedCount > 0)
            lines.Add($"Стоимость сопоставимой части: {Rubles(comparison.BaseTotal)} → {Rubles(comparison.CurrentTotal)}.");
        if (comparison.ChangePercent is { } change)
            lines.Add($"Изменение: {change.ToString("+0.##;-0.##;0", CultureInfo.GetCultureInfo("ru-RU"))}%.");
        else
            lines.Add("Процент изменения посчитать нельзя.");
        await SendLinesAsync(bot, chatId, lines, ct);
    }

    private static bool TryParseMonth(string text, out DateTime month) =>
        DateTime.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out month)
        && month < new DateTime(9999, 12, 1);

    private static bool TryParsePage(string text, out int page) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out page)
        && page is > 0 and <= int.MaxValue / PageSize;

    private static bool TryParseQuantity(string text, out decimal quantity) =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out quantity)
        && quantity is > 0 and <= 1_000_000;

    private static string PriceOrMissing(Money? money) => money is { } price ? Rubles(price) : "нет покупок";

    private static string Rubles(Money money) => $"{money.Rubles.ToString("0.00", CultureInfo.GetCultureInfo("ru-RU"))} ₽";

    private static string Number(decimal value) => value.ToString("0.############################", CultureInfo.GetCultureInfo("ru-RU"));

    private static string Label(string text, int limit = 70, bool singleLine = true)
    {
        text = (singleLine ? text.ReplaceLineEndings(" ") : text).Trim();
        if (text.Length <= limit)
            return text;
        var end = limit - 1;
        if (char.IsHighSurrogate(text[end - 1]))
            end--;
        return text[..end] + "…";
    }

    private static InlineKeyboardButton[] Row(string text, string data) =>
        [InlineKeyboardButton.WithCallbackData(text, data)];

    private static Task SendAsync(ITelegramBotClient bot, long chatId, string text, CancellationToken ct) =>
        bot.SendMessage(chatId, text, cancellationToken: ct);

    private static async Task SendLinesAsync(
        ITelegramBotClient bot, long chatId, IEnumerable<string> lines, CancellationToken ct)
    {
        var message = new StringBuilder();
        foreach (var line in lines)
        {
            if (message.Length + line.Length + 1 > 3500)
            {
                await SendAsync(bot, chatId, message.ToString(), ct);
                message.Clear();
            }
            message.AppendLine(line);
        }

        if (message.Length > 0)
            await SendAsync(bot, chatId, message.ToString(), ct);
    }
}
