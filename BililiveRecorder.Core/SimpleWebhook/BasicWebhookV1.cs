using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using BililiveRecorder.Core.Config.V3;
using Newtonsoft.Json;
using Serilog;

namespace BililiveRecorder.Core.SimpleWebhook
{
    internal class BasicWebhookV1
    {
        private readonly ILogger logger = Log.ForContext<BasicWebhookV1>();

        private readonly HttpClient client;
        private readonly ConfigV3 config;

        public BasicWebhookV1(ConfigV3 config)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));

            this.client = new HttpClient();
            this.client.DefaultRequestHeaders.Add("User-Agent", $"BililiveRecorder/{GitVersionInformation.FullSemVer}");
        }

        public async Task SendAsync(RecordEndData data)
        {
            var urls = this.config.Global.WebHookUrls;
            if (string.IsNullOrWhiteSpace(urls))
                return;

            var dataStr = JsonConvert.SerializeObject(data, Formatting.None);

            var bytes = Encoding.UTF8.GetBytes(dataStr);

            var tasks = urls!
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => this.SendImplAsync(x, bytes));

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        private async Task SendImplAsync(string url, byte[] data)
        {
            if (!BasicWebhookV2.IsUrlAllowed(url))
            {
                this.logger.Warning("Webhook v1 地址不受支持，已跳过");
                return;
            }

            for (var i = 0; i < 3; i++)
                try
                {
                    if (i > 0)
                        await Task.Delay(i * 1000);

                    using var body = new ByteArrayContent(data);
                    body.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                    using var result = await this.client.PostAsync(url, body).ConfigureAwait(false);
                    result.EnsureSuccessStatusCode();
                    this.logger.Debug("发送 Webhook v1 成功");
                    return;
                }
                catch (Exception ex)
                {
                    this.logger.Warning("发送 Webhook v1 失败（第 {Attempt} 次，{ErrorType}）", i + 1, ex.GetType().Name);
                }
        }
    }
}
