using System.Globalization;
using System.Text.Json;
using ClaimTrack.Contracts;

namespace ClaimTrack.Worker.Messaging;

/// <summary>Turns a claim event into the text the claimant reads.</summary>
public static class NotificationMessages
{
    /// <summary>Rejects a payload with missing or null fields instead of filling in defaults.</summary>
    public static readonly JsonSerializerOptions StrictJson = new(ClaimEventJson.Options)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    /// <returns>The message, or null when the claimant is not told about this event.</returns>
    /// <exception cref="JsonException">Unknown event type or invalid payload.</exception>
    public static string? For(ClaimEventEnvelope e)
    {
        var claim = $"claim {e.ClaimNumber}";

        switch (e.EventType)
        {
            case ClaimEventTypes.ClaimSubmitted:
                return $"We have received your {claim}.";
            case ClaimEventTypes.ClaimAssigned:
                return $"A claims officer has been assigned to your {claim}.";
            case ClaimEventTypes.ReserveSet:
                // The reserve is the insurer's internal estimate: claimants are not told about it.
                return null;
            case ClaimEventTypes.InformationRequested:
                return $"We need more information for your {claim}: {Read<InformationRequestedData>(e).Question}";
            case ClaimEventTypes.InformationProvided:
                return $"Thank you, we have received your response for {claim}.";
            case ClaimEventTypes.ClaimApproved:
                var approved = Read<ClaimApprovedData>(e);
                return $"Your {claim} has been approved for {Money(approved.Amount, approved.Currency)}.";
            case ClaimEventTypes.ClaimSettled:
                var settled = Read<ClaimSettledData>(e);
                return $"Your {claim} has been settled for {Money(settled.Amount, settled.Currency)}.";
            case ClaimEventTypes.ClaimRejected:
                return $"Your {claim} has been rejected. Reason: {Read<ClaimRejectedData>(e).Reason}";
            default:
                throw new JsonException($"Unknown event type '{e.EventType}'.");
        }
    }

    private static T Read<T>(ClaimEventEnvelope e) =>
        e.Data.Deserialize<T>(StrictJson) ?? throw new JsonException($"{e.EventType} has no data.");

    private static string Money(decimal amount, string currency) =>
        $"{currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}";
}
