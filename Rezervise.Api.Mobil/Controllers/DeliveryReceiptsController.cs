using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervise.Application.Features.Capacity;

namespace Rezervise.Api.Mobil.Controllers;

[ApiController, Route("api/v2/messaging/receipts")]
public sealed class DeliveryReceiptsController(Messaging messages, IConfiguration config) : ControllerBase
{
    public record ReceiptBody(string Channel, string ProviderId, string Status);

    [HttpPost, AllowAnonymous, RequestSizeLimit(8192)]
    public async Task<IActionResult> Receive([FromBody] ReceiptBody body, CancellationToken ct)
    {
        var secret = config["Messaging:ReceiptSecret"];
        var stamp = Request.Headers["X-Receipt-Time"].ToString();
        if (secret is not { Length: >= 32 } || !long.TryParse(stamp, out var time) ||
            Math.Abs((decimal)DateTimeOffset.UtcNow.ToUnixTimeSeconds() - time) > 300 ||
            string.IsNullOrWhiteSpace(body.ProviderId) || body.ProviderId.Any(char.IsControl)) return Unauthorized();
        var data = Encoding.UTF8.GetBytes($"{stamp}\n{body.Channel}\n{body.ProviderId}\n{body.Status}");
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), data);
        byte[] signature;
        try { signature = Convert.FromHexString(Request.Headers["X-Receipt-Signature"].ToString()); }
        catch (FormatException) { return Unauthorized(); }
        if (!CryptographicOperations.FixedTimeEquals(expected, signature)) return Unauthorized();
        return await messages.Receipt(body.Channel, body.ProviderId, body.Status, ct) ? Ok() : NotFound();
    }
}
