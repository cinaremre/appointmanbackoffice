using System.Net.Http.Headers;
using Microsoft.AspNetCore.DataProtection;
using System.Text;
using System.Text.Json;
using Rezervise.Application.Features.Capacity;

namespace Rezervise.Api.Shared;

public sealed class ChannelSender(HttpClient client, IConfiguration config, IHostEnvironment environment, ILogger<ChannelSender> logger, IDataProtectionProvider keys) : IMessageSender
{
    private readonly IDataProtector protector = keys.CreateProtector("Rezervise.Notification.v1");
    public string Seal(string message) => protector.Protect(message);
    public string Open(string message) => protector.Unprotect(message);
    private bool Simulation => environment.IsDevelopment() || environment.IsEnvironment("Test") || environment.IsEnvironment("Testing");

    public bool Enabled(string channel)
    {
        if (Simulation) return true;
        if (!config.GetValue<bool>("Messaging:Enabled")) return false;
        var keys = channel == "Sms" ? new[] { "Netgsm:Username", "Netgsm:Password", "Netgsm:Header" } :
            new[] { "WhatsApp:PhoneId", "WhatsApp:Version", "WhatsApp:Token", "WhatsApp:Template" };
        return keys.All(key => !string.IsNullOrWhiteSpace(config["Messaging:" + key]));
    }

    public async Task<Delivery> Send(string channel, string phone, string template, string text, CancellationToken ct)
    {
        if (Simulation)
        {
            logger.LogInformation("Simülasyon {Channel} {Template}", channel, template);
            return new Delivery(true, "sim-" + Guid.NewGuid().ToString("N"));
        }
        if (!Enabled(channel)) return new Delivery(false, Error: "Sağlayıcı kapalı.");
        var options = config.GetSection("Messaging");
        var sms = channel == "Sms";
        var endpoint = sms ? "https://api.netgsm.com.tr/sms/rest/v2/send" :
            $"https://graph.facebook.com/{options["WhatsApp:Version"]}/{options["WhatsApp:PhoneId"]}/messages";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        if (sms)
        {
            var credentials = Encoding.UTF8.GetBytes(options["Netgsm:Username"] + ":" + options["Netgsm:Password"]);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
            var no = phone.StartsWith("+90") ? phone[3..] : "00" + phone.TrimStart('+');
            request.Content = JsonContent.Create(new { msgheader = options["Netgsm:Header"], messages = new[] { new { no, msg = text } }, encoding = "TR" });
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options["WhatsApp:Token"]);
            request.Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                to = phone.TrimStart('+'),
                type = "template",
                template = new
                {
                    name = options["WhatsApp:Template"],
                    language = new { code = "tr" },
                    components = new[] { new { type = "body", parameters = new[] { new { type = "text", text } } } }
                }
            });
        }
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return new Delivery(false, Error: "HTTP " + (int)response.StatusCode, Retry: (int)response.StatusCode is 429 or 503);
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = json.RootElement;
            if (sms && root.TryGetProperty("code", out var code) && code.ToString() == "00" && root.TryGetProperty("jobid", out var job))
                return new Delivery(true, job.ToString());
            if (!sms && root.TryGetProperty("messages", out var items) && items.GetArrayLength() > 0 && items[0].TryGetProperty("id", out var id))
                return new Delivery(true, id.ToString());
            return new Delivery(false, Error: "Sağlayıcı mesajı kabul etmedi.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException)
        {
            return new Delivery(false, Error: "Sağlayıcı yanıtı doğrulanamadı.", Uncertain: true);
        }
    }
}
