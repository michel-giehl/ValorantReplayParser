using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Replay.Models.Descriptors;
using Replay.Models.Events;
using Replay.Valorant.Events.Combat;
using Replay.Valorant.Events.Movement;
using Replay.Valorant.Events.Nearsights;

namespace CliReader.JsonExport;

/// <summary>
/// Writes any event as one JSON object: its type, then the members the event record declares, in their order and
/// under their snake_case names. A new event needs no code here.
/// </summary>
internal sealed class ReplayEventJsonWriter
{
    private static readonly ConcurrentDictionary<Type, Member[]> Members = new();
    private static readonly ConcurrentDictionary<Type, string> TypeNames = new();

    private readonly ReplayJsonNormalizer _normalizer;

    public ReplayEventJsonWriter(ReplayJsonNormalizer normalizer)
    {
        _normalizer = normalizer;
    }

    /// <summary>The <c>type</c> an event record is written with.</summary>
    public static string TypeName(Type eventType) =>
        TypeNames.GetOrAdd(eventType, static type => ReplayJsonNormalizer.ToSnakeCase(type.Name));

    public void WriteEvent(Utf8JsonWriter writer, ReplayEvent replayEvent)
    {
        writer.WriteStartObject();
        writer.WriteString("type", TypeName(replayEvent.GetType()));
        WriteMembers(writer, replayEvent);
        writer.WriteEndObject();
    }

    /// <summary>Movement has its own flat shape: the move's members sit beside those of the event.</summary>
    public void WriteMovement(
        Utf8JsonWriter writer, RemoteCharacterMovementReceived movement)
    {
        var move = movement.Move;
        writer.WriteStartObject();
        writer.WriteString("type", "remote_character_movement");
        writer.WriteNumber("time_ms", ToMilliseconds(movement.TimeSeconds));
        writer.WriteNumber("packet_id", movement.PacketId);
        writer.WriteNumber("actor_net_guid", movement.ActorNetGuid);
        writer.WriteNumber("object_net_guid", movement.ObjectNetGuid);
        writer.WriteNumber("channel", movement.ChannelIndex);
        writer.WriteNumber("shooter_character_net_guid", movement.ShooterCharacterNetGuidValue);
        writer.WriteNumber("update_index", movement.UpdateIndex);
        writer.WriteNumber("move_index", movement.MoveIndex);
        writer.WritePropertyName("position");
        ReplayJsonNormalizer.WriteVector(writer, move.Position);
        writer.WriteNumber("yaw", move.Yaw);
        writer.WriteNumber("pitch", move.Pitch);
        WriteNullableValue(writer, "velocity", move.Velocity);
        writer.WriteNumber("timestamp", move.Timestamp);
        writer.WriteNumber("movement_state", move.MovementState);
        writer.WriteNumber("mode_flags", move.ModeFlags);
        writer.WriteNumber("marker", move.Marker);
        writer.WriteNumber("move_type", move.MoveType);
        writer.WritePropertyName("rotation_input");
        ReplayJsonNormalizer.WriteVector(writer, move.RotationInput);
        WriteNullableValue(writer, "variant1_vector", move.Variant1Vector);
        writer.WriteNumber("rotation_yaw_multiplier", move.RotationYawMultiplier);
        writer.WriteBoolean("has_optional_movement_value", move.HasOptionalMovementValue);
        WriteNullableValue(writer, "optional_movement_raw_byte", move.OptionalMovementRawByte);
        WriteNullableValue(writer, "optional_movement_value", move.OptionalMovementValue);
        writer.WriteBoolean("flag48", move.Flag48);
        writer.WriteNumber("packed_angles", move.PackedAngles);
        writer.WriteNumber("raw_yaw", move.RawYaw);
        writer.WriteNumber("raw_pitch", move.RawPitch);
        WriteNullableValue(writer, "variant0_has_external_character_ref", move.Variant0HasExternalCharacterRef);
        WriteNullableValue(writer, "variant0_packed_angles", move.Variant0PackedAngles);
        WriteNullableValue(writer, "variant1_flag", move.Variant1Flag);
        writer.WriteBoolean("error_sentinel", move.ErrorSentinel);
        writer.WriteEndObject();
    }

    private void WriteMembers(Utf8JsonWriter writer, object record)
    {
        foreach (var member in Members.GetOrAdd(record.GetType(), MembersOf))
        {
            var value = member.Property.GetValue(record);
            writer.WritePropertyName(member.Name);
            if (member.IsReplayTime) writer.WriteNumberValue(ToMilliseconds((float)value!));
            else WriteValue(writer, value);
        }
    }

    private void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            // Event data like the event itself. Decoded payloads instead keep their native member names.
            case ValorantShot or ValorantEquippable or ActorOwnerReferences or DecodedReplayField:
                writer.WriteStartObject();
                WriteMembers(writer, value);
                writer.WriteEndObject();
                break;
            case IReadOnlyList<DecodedReplayField> fields:
                writer.WriteStartArray();
                foreach (var field in fields) WriteValue(writer, field);
                writer.WriteEndArray();
                break;
            case ExportCategory categories:
                WriteCategories(writer, categories);
                break;
            default:
                _normalizer.WriteValue(writer, value);
                break;
        }
    }

    private static Member[] MembersOf(Type record) => record.GetConstructors().Single().GetParameters()
        .Select(parameter => new Member(
            JsonEncodedText.Encode(MemberName(parameter.Name!)),
            record.GetProperty(parameter.Name!)!,
            parameter.Name is nameof(ReplayEvent.TimeSeconds)
                or nameof(ValorantNearsightPlayerEffectEnded.AppliedTimeSeconds)))
        .ToArray();

    private static string MemberName(string name) => name switch
    {
        nameof(ReplayEvent.TimeSeconds) => "time_ms",
        nameof(ValorantNearsightPlayerEffectEnded.AppliedTimeSeconds) => "applied_time_ms",
        nameof(ActorSpawned.ChannelIndex) => "channel",
        _ => ReplayJsonNormalizer.ToSnakeCase(name),
    };

    private static long ToMilliseconds(float seconds) =>
        float.IsFinite(seconds)
            ? (long)Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero)
            : 0;

    private static void WriteCategories(Utf8JsonWriter writer, ExportCategory categories)
    {
        writer.WriteStartArray();
        foreach (var category in Enum.GetValues<ExportCategory>())
        {
            if (category is ExportCategory.None or ExportCategory.All || !categories.HasFlag(category))
            {
                continue;
            }

            writer.WriteStringValue(ReplayJsonNormalizer.ToSnakeCase(category.ToString()));
        }

        writer.WriteEndArray();
    }

    private void WriteNullableValue(Utf8JsonWriter writer, string name, object? value)
    {
        writer.WritePropertyName(name);
        _normalizer.WriteValue(writer, value);
    }

    /// <summary>One member of an event record. A replay time is written in milliseconds; durations stay in seconds.</summary>
    private readonly record struct Member(JsonEncodedText Name, PropertyInfo Property, bool IsReplayTime);
}
