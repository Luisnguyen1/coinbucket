using System.Text.Json;
using CoinBucket.Modules.Trading.Domain.Engine;

namespace CoinBucket.Modules.Trading.Infrastructure.Persistence;

/// <summary>
/// JSON contracts for the command log and snapshots. Round-trip must be lossless for the polymorphic
/// command hierarchy (the discriminator lives on the domain records) and the snapshot state; replay depends
/// on parsing back exactly what was logged.
/// </summary>
public static class EngineJson
{
    static EngineJson()
    {
        // The log and snapshot columns are jsonb, which normalizes key order (length-then-bytes) — the
        // $type discriminator can therefore arrive after payload properties. Without this flag STJ
        // ignores an out-of-order discriminator and replay fails with "must specify a type discriminator".
        Options.AllowOutOfOrderMetadataProperties = true;
    }

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General);

    public static string SerializeCommand(EngineCommand command) => JsonSerializer.Serialize(command, Options);

    public static EngineCommand DeserializeCommand(string json) =>
        JsonSerializer.Deserialize<EngineCommand>(json, Options)
        ?? throw new InvalidOperationException("Deserialized engine command must not be null.");

    public static string SerializeSnapshot(EngineSnapshotState snapshot) => JsonSerializer.Serialize(snapshot, Options);

    public static EngineSnapshotState DeserializeSnapshot(string json) =>
        JsonSerializer.Deserialize<EngineSnapshotState>(json, Options)
        ?? throw new InvalidOperationException("Deserialized engine snapshot must not be null.");
}
