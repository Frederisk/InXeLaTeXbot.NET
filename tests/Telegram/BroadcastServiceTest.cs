using InXeLaTeXbot.Telegram;
using InXeLaTeXbot.Tests.Support;

using Telegram.Bot.Requests;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Tests.Telegram;

public sealed class BroadcastServiceTest {
    [Fact]
    public async Task TestBroadcasting() {
        RecordingTelegramBotClient bot = new() { ResponseFactory = _ => null };
        BroadcastService sut = new(bot, CancellationToken.None);
        String message = "Test message: hello! Sorry, you were not supposed to receive this..."
                         + " I'm just trying something with broadcasting =)";

        await sut.BroadcastHtmlMessageAsync(
            message,
            Enumerable.Range(0, 20).Select(id => (Int64)id),
            ParseMode.Markdown,
            force: true);

        List<SendMessageRequest> requests = bot.FindRequests<SendMessageRequest>().ToList();
        Assert.Equal(20, requests.Count);
        Assert.All(requests, request => Assert.Equal(message, request.Text));
        Assert.Equal(
            Enumerable.Range(0, 20).Select(id => (Int64)id),
            requests.Select(request => request.ChatId!.Identifier!.Value));
    }
}
