using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Мережевий протокол режиму спостерігача.
///
/// ПК-господар грає звичайний забіг і надсилає знімки стану світу по TCP.
/// ПК-спостерігач будує ту саму арену локально й лише відтворює отримані
/// позиції, тому йому не потрібні ані фізика, ані AI.
///
/// Кожне повідомлення: [int32 довжина][байт типу][дані].
/// </summary>
public enum LanMessage : byte
{
    Hello = 1,
    Snapshot = 2
}

[Flags]
public enum LanPlayerFlags : byte
{
    None = 0,
    Moving = 1,
    Firing = 2,
    Rolling = 4,
    Phased = 8
}

public sealed class LanHello
{
    public int Version;
    public MapType Map;
    public CharacterId Character;
    public float RunDuration;
    public int Darkness;
}

public struct LanPlayerState
{
    public int Id;
    public Vector3 Position;
    public float Yaw;
    public float Pitch;
    public float Health01;
    public int Level;
    public LanPlayerFlags Flags;
}

public struct LanEnemyState
{
    public int Id;
    public EnemyKind Kind;
    public EnemyTier Tier;
    public Vector3 Position;
    public float Yaw;
    public float Health01;
    public float Scale;
    public bool Skeleton;
}

public sealed class LanSnapshot
{
    public int Frame;
    public RunState State;
    public float Elapsed;
    public int Kills;
    public bool HasPlayer;
    public LanPlayerState Player;
    public readonly List<LanEnemyState> Enemies = new List<LanEnemyState>(256);
}

public static class LanProtocol
{
    public const int Version = 1;
    public const int DefaultPort = 47777;
    public const float SnapshotInterval = 1f / 20f;
    // Захист від пошкодженого/чужого пакета: більше за це не читаємо.
    const int MaxPayload = 4 * 1024 * 1024;
    const int MaxEnemies = 2000;

    public static void WriteHello(BinaryWriter writer, LanHello hello)
    {
        writer.Write((byte)LanMessage.Hello);
        writer.Write(hello.Version);
        writer.Write((byte)hello.Map);
        writer.Write((byte)hello.Character);
        writer.Write(hello.RunDuration);
        writer.Write(hello.Darkness);
    }

    public static LanHello ReadHello(BinaryReader reader)
    {
        var hello = new LanHello
        {
            Version = reader.ReadInt32(),
            Map = (MapType)reader.ReadByte(),
            Character = (CharacterId)reader.ReadByte(),
            RunDuration = reader.ReadSingle(),
            Darkness = reader.ReadInt32()
        };
        return hello;
    }

    public static void WriteSnapshot(BinaryWriter writer, LanSnapshot snapshot)
    {
        writer.Write((byte)LanMessage.Snapshot);
        writer.Write(snapshot.Frame);
        writer.Write((byte)snapshot.State);
        writer.Write(snapshot.Elapsed);
        writer.Write(snapshot.Kills);
        writer.Write(snapshot.HasPlayer);

        if (snapshot.HasPlayer)
        {
            var p = snapshot.Player;
            writer.Write(p.Id);
            writer.Write(p.Position.x);
            writer.Write(p.Position.y);
            writer.Write(p.Position.z);
            writer.Write(p.Yaw);
            writer.Write(p.Pitch);
            writer.Write(p.Health01);
            writer.Write(p.Level);
            writer.Write((byte)p.Flags);
        }

        int count = snapshot.Enemies.Count;
        writer.Write(count);
        for (int i = 0; i < count; i++)
        {
            var e = snapshot.Enemies[i];
            writer.Write(e.Id);
            writer.Write((byte)e.Kind);
            writer.Write((byte)e.Tier);
            writer.Write((byte)(e.Skeleton ? 1 : 0));
            writer.Write(e.Position.x);
            writer.Write(e.Position.y);
            writer.Write(e.Position.z);
            writer.Write(e.Yaw);
            writer.Write(e.Health01);
            writer.Write(e.Scale);
        }
    }

    public static LanSnapshot ReadSnapshot(BinaryReader reader)
    {
        var snapshot = new LanSnapshot
        {
            Frame = reader.ReadInt32(),
            State = (RunState)reader.ReadByte(),
            Elapsed = reader.ReadSingle(),
            Kills = reader.ReadInt32(),
            HasPlayer = reader.ReadBoolean()
        };

        if (snapshot.HasPlayer)
        {
            snapshot.Player = new LanPlayerState
            {
                Id = reader.ReadInt32(),
                Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                Yaw = reader.ReadSingle(),
                Pitch = reader.ReadSingle(),
                Health01 = reader.ReadSingle(),
                Level = reader.ReadInt32(),
                Flags = (LanPlayerFlags)reader.ReadByte()
            };
        }

        int count = reader.ReadInt32();
        if (count < 0 || count > MaxEnemies)
            throw new InvalidDataException("Некоректна кількість ворогів: " + count);

        snapshot.Enemies.Clear();
        for (int i = 0; i < count; i++)
        {
            snapshot.Enemies.Add(new LanEnemyState
            {
                Id = reader.ReadInt32(),
                Kind = (EnemyKind)reader.ReadByte(),
                Tier = (EnemyTier)reader.ReadByte(),
                Skeleton = reader.ReadByte() != 0,
                Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                Yaw = reader.ReadSingle(),
                Health01 = reader.ReadSingle(),
                Scale = reader.ReadSingle()
            });
        }

        return snapshot;
    }

    /// <summary>Читає одне повідомлення з потоку; повертає null у кінці з'єднання.</summary>
    public static object ReadMessage(Stream stream)
    {
        var header = new byte[4];
        if (!ReadExact(stream, header, 4))
            return null;

        int length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > MaxPayload)
            throw new InvalidDataException("Некоректна довжина пакета: " + length);

        var payload = new byte[length];
        if (!ReadExact(stream, payload, length))
            return null;

        using (var memory = new MemoryStream(payload, false))
        using (var reader = new BinaryReader(memory))
        {
            var type = (LanMessage)reader.ReadByte();
            switch (type)
            {
                case LanMessage.Hello: return ReadHello(reader);
                case LanMessage.Snapshot: return ReadSnapshot(reader);
                default: return null;
            }
        }
    }

    public static bool ReadExact(Stream stream, byte[] buffer, int count)
    {
        int offset = 0;
        while (offset < count)
        {
            int read = stream.Read(buffer, offset, count - offset);
            if (read <= 0)
                return false;
            offset += read;
        }
        return true;
    }

    public static void WriteFrame(Stream stream, byte[] buffer, int length)
    {
        stream.Write(buffer, 0, length);
        stream.Flush();
    }
}
