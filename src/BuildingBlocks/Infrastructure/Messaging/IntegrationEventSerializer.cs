using System.Text.Json;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/// <summary>Serializes integration events to and from outbox/inbox rows.</summary>
public static class IntegrationEventSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The stored type name: "Namespace.TypeName, AssemblyName" (no version, so upgrades keep working).</summary>
    public static string TypeName(Type eventType) => $"{eventType.FullName}, {eventType.Assembly.GetName().Name}";

    public static (string Type, string Content) Serialize(IIntegrationEvent integrationEvent)
    {
        var type = integrationEvent.GetType();
        return (TypeName(type), JsonSerializer.Serialize(integrationEvent, type, Options));
    }

    public static IIntegrationEvent Deserialize(string typeName, string content)
    {
        var type = Type.GetType(typeName, throwOnError: true)!;
        return (IIntegrationEvent)(JsonSerializer.Deserialize(content, type, Options)
            ?? throw new InvalidOperationException($"Could not deserialize message of type {typeName}."));
    }
}
