using System.Globalization;

using InXeLaTeXbot;

using Telegram.Bot;

String? token = Environment.GetEnvironmentVariable("BOT_TOKEN");
String? groupId = Environment.GetEnvironmentVariable("GROUP_ID");

Int64 chatId = Int64.Parse(groupId!, CultureInfo.InvariantCulture);

TelegramBotClient bot = new(token!);
InXeLaTeXbot.InXeLaTeXbot inXeLaTeXbot = new(bot, chatId);
inXeLaTeXbot.Launch();
