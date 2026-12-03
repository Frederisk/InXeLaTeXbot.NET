using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests.Support;

/// <summary>
/// Minimal <see cref="ITelegramBotClient"/> implementation. In Telegram.Bot v22 the public
/// Send*/Answer* helpers are extension methods over <c>SendRequest</c>, so recording the
/// requests is the equivalent of the Python tests spying on <c>bot.sendPhoto</c> etc.
/// </summary>
internal sealed class RecordingTelegramBotClient : ITelegramBotClient {
    public List<Object> Requests { get; } = [];

    public Func<Object, Object?> ResponseFactory { get; set; } = _ => null;

    public Boolean LocalBotServer => false;

    public Int64 BotId => 0;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    public IExceptionParser ExceptionsParser { get; set; } = new DefaultExceptionParser();

    public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest {
        add { }
        remove { }
    }

    public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived {
        add { }
        remove { }
    }

    public IEnumerable<TRequest> FindRequests<TRequest>() {
        return this.Requests.OfType<TRequest>();
    }

    public TRequest? FindLastRequest<TRequest>()
        where TRequest : class {
        return this.Requests.OfType<TRequest>().LastOrDefault();
    }

    public Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) {
        this.Requests.Add(request);
        Object? response = this.ResponseFactory(request);
        if (response is TResponse typedResponse) {
            return Task.FromResult(typedResponse);
        }

        // Requests such as AnswerInlineQuery expect a Boolean; the configured factory may
        // return a Message for the Send* calls, so fall back to the default value.
        return Task.FromResult<TResponse>(default!);
    }

    public Task DownloadFile(String filePath, Stream destination, CancellationToken cancellationToken = default) {
        return Task.CompletedTask;
    }

    public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) {
        return Task.CompletedTask;
    }

    public Task<Boolean> TestApi(CancellationToken cancellationToken = default) {
        return Task.FromResult(true);
    }
}
