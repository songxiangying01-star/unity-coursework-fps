using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace AceSquaredCourseworkServer;

internal static class Program
{
    public static async Task Main()
    {
        Console.Title = "Ace Squared Coursework C# Server";
        Console.OutputEncoding = Encoding.UTF8;

        using CourseworkServer server = new(26950, "nuketown");
        await server.StartAsync().ConfigureAwait(false);

        Console.WriteLine("Ace Squared C# TCP server is running.");
        Console.WriteLine("Protocol: TCP");
        Console.WriteLine("Address: 127.0.0.1:26950");
        Console.WriteLine("Open two Unity GameClient windows and click Connect/Start Game.");
        Console.WriteLine("Type quit or exit and press Enter to stop.");
        Console.WriteLine();

        using CancellationTokenSource shutdown = new();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            shutdown.Cancel();
        };

        while (!shutdown.IsCancellationRequested)
        {
            string? command = Console.ReadLine();
            if (command is null)
            {
                try
                {
                    await Task.Delay(250, shutdown.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            if (string.Equals(command, "quit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(command, "exit", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        await server.StopAsync().ConfigureAwait(false);
    }
}

internal sealed class CourseworkServer : IDisposable
{
    private const string Version = "0.3";
    private const byte StartingClassId = 2;
    private const int MaxPlayers = 32;
    private readonly ConcurrentDictionary<int, ClientSession> clients = new();
    private readonly TcpListener listener;
    private readonly CancellationTokenSource lifetime = new();
    private readonly byte[] mapBytes;
    private readonly byte[] mapHash;
    private readonly string mapName;
    private int nextClientId;

    public CourseworkServer(int port, string mapName)
    {
        this.mapName = mapName;
        listener = new TcpListener(IPAddress.Any, port);
        mapBytes = File.ReadAllBytes(ResolveMapPath(mapName));
        mapHash = SHA256.HashData(mapBytes);
    }

    public Task StartAsync()
    {
        listener.Start();
        _ = Task.Run(AcceptLoopAsync);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        lifetime.Cancel();
        listener.Stop();

        foreach (ClientSession client in clients.Values)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!lifetime.IsCancellationRequested)
        {
            try
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync(lifetime.Token).ConfigureAwait(false);
                int id = AllocateClientId();
                ClientSession session = new(id, tcpClient, this);

                if (!clients.TryAdd(id, session))
                {
                    await session.DisposeAsync().ConfigureAwait(false);
                    continue;
                }

                Console.WriteLine($"Client {id} connected from {tcpClient.Client.RemoteEndPoint}");
                _ = Task.Run(() => session.RunAsync(lifetime.Token));

                await session.SendAsync(ServerPacketFactory.Welcome(id, Version, StartingClassId, isAdmin: false), lifetime.Token).ConfigureAwait(false);
                await session.SendAsync(ServerPacketFactory.MapName(mapName), lifetime.Token).ConfigureAwait(false);
                await session.SendAsync(ServerPacketFactory.MapHash(mapHash), lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Accept error: {ex.Message}");
            }
        }
    }

    private int AllocateClientId()
    {
        for (int i = 0; i < MaxPlayers; i++)
        {
            int candidate = Interlocked.Increment(ref nextClientId);
            if (candidate > MaxPlayers)
            {
                Interlocked.Exchange(ref nextClientId, 1);
                candidate = 1;
            }

            if (!clients.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Server is full.");
    }

    public async Task HandlePacketAsync(ClientSession sender, PacketReader packet, CancellationToken cancellationToken)
    {
        int packetId = packet.ReadInt();
        switch ((ClientPackets)packetId)
        {
            case ClientPackets.WelcomeReceived:
                packet.ReadInt();
                sender.Name = NormalizeName(packet.ReadString(), sender.Id);
                Console.WriteLine($"Client {sender.Id} joined as {sender.Name}");
                break;

            case ClientPackets.ClientHasMap:
                if (!packet.ReadBool())
                {
                    await sender.SendAsync(ServerPacketFactory.MapData(mapBytes), cancellationToken).ConfigureAwait(false);
                }
                break;

            case ClientPackets.MapLoadingDone:
                await sender.SendAsync(ServerPacketFactory.NoUpdatedBlocks(), cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.LoadingUpdatedBlocksDone:
                sender.MapLoaded = true;
                await SendIntoGameAsync(sender, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.LoadedPlayerId:
                sender.FinishedLoadingPlayers = true;
                await sender.SendAsync(ServerPacketFactory.TeamChanged(sender.Id, sender.TeamId), cancellationToken).ConfigureAwait(false);
                await BroadcastServerMessageAsync($"{sender.Name} connected.", cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PlayerPosition:
                sender.Position = packet.ReadVector3();
                sender.Rotation = packet.ReadQuaternion();
                sender.LookDirection = packet.ReadVector3();
                sender.Crouching = packet.ReadBool();
                sender.Velocity = packet.ReadVector3();
                if (sender.Spawned)
                {
                    await BroadcastAsync(ServerPacketFactory.PlayerPosition(sender), sender.Id, cancellationToken).ConfigureAwait(false);
                    await BroadcastAsync(ServerPacketFactory.PlayerRotation(sender), sender.Id, cancellationToken).ConfigureAwait(false);
                }
                break;

            case ClientPackets.PlayerSelectedItemChange:
                sender.SelectedItem = packet.ReadInt();
                await BroadcastAsync(ServerPacketFactory.SelectedItem(sender.SelectedItem, sender.Id), sender.Id, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PlayerPhysicsShoot:
                Vector3 physicsDir = packet.ReadVector3();
                Vector3 shootFrom = packet.ReadVector3();
                Quaternion instantiateRotation = packet.ReadQuaternion();
                await BroadcastAsync(
                    ServerPacketFactory.AmmoSimulation(sender.Id, physicsDir, shootFrom, sender.SelectedItemForDamage, instantiateRotation),
                    sender.Id,
                    cancellationToken).ConfigureAwait(false);
                await HandleShotAsync(sender, shootFrom, physicsDir, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PlayerShoot:
                Vector3 dir = packet.ReadVector3();
                Vector3 origin = sender.Position + new Vector3(0f, 1.4f, 0f);
                await BroadcastAsync(ServerPacketFactory.MuzzleFlash(sender.Id), sender.Id, cancellationToken).ConfigureAwait(false);
                await HandleShotAsync(sender, origin, dir, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PlayerChatMessage:
                int messageLength = packet.ReadInt();
                byte[] message = packet.ReadBytes(Math.Min(messageLength, 255));
                await BroadcastAsync(ServerPacketFactory.Chat(sender.Id, message), null, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.TeamChangeRequest:
                sender.TeamId = Math.Clamp(packet.ReadInt(), 0, 1);
                await BroadcastAsync(ServerPacketFactory.TeamChanged(sender.Id, sender.TeamId), null, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PlayerAnimationTrigger:
                await BroadcastAsync(ServerPacketFactory.Animation(sender.Id, packet.ReadInt()), sender.Id, cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.PingMessage:
                packet.ReadByte();
                await sender.SendAsync(ServerPacketFactory.PingAck(), cancellationToken).ConfigureAwait(false);
                break;

            case ClientPackets.CommandWithArgs:
                Console.WriteLine($"Client {sender.Id} command: {packet.ReadString()}");
                break;

            default:
                break;
        }
    }

    public async Task RemoveClientAsync(ClientSession client)
    {
        if (!clients.TryRemove(client.Id, out _))
        {
            return;
        }

        Console.WriteLine($"Client {client.Id} disconnected");
        if (client.Spawned)
        {
            await BroadcastAsync(ServerPacketFactory.PlayerDisconnected(client.Id), client.Id, CancellationToken.None).ConfigureAwait(false);
            await BroadcastServerMessageAsync($"{client.Name} disconnected.", CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task SendIntoGameAsync(ClientSession client, CancellationToken cancellationToken)
    {
        if (client.Spawned)
        {
            return;
        }

        client.Position = SpawnPoint(client.Id);
        client.Rotation = Quaternion.Identity;
        client.LookDirection = new Vector3(0f, 0f, 1f);
        client.Health = 100f;
        client.Spawned = true;

        foreach (ClientSession existing in clients.Values.OrderBy(x => x.Id))
        {
            if (existing.Spawned && existing.Id != client.Id)
            {
                await client.SendAsync(ServerPacketFactory.SpawnPlayer(existing), cancellationToken).ConfigureAwait(false);
                if (existing.SelectedItem >= 0)
                {
                    await client.SendAsync(ServerPacketFactory.SelectedItem(existing.SelectedItem, existing.Id), cancellationToken).ConfigureAwait(false);
                }
            }
        }

        await BroadcastAsync(ServerPacketFactory.SpawnPlayer(client), null, cancellationToken).ConfigureAwait(false);
        await client.SendAsync(ServerPacketFactory.Health(client.Id, client.Health), cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleShotAsync(ClientSession shooter, Vector3 origin, Vector3 direction, CancellationToken cancellationToken)
    {
        if (direction.LengthSquared < 0.001f)
        {
            return;
        }

        Vector3 normal = direction.Normalized();
        ClientSession? hit = null;
        float nearest = float.MaxValue;

        foreach (ClientSession target in clients.Values)
        {
            if (!target.Spawned || target.Id == shooter.Id || target.Health <= 0f)
            {
                continue;
            }

            Vector3 toTarget = target.Position + new Vector3(0f, 1f, 0f) - origin;
            float projection = Vector3.Dot(toTarget, normal);
            if (projection < 0f || projection > 120f)
            {
                continue;
            }

            Vector3 closest = origin + normal * projection;
            float distance = Vector3.Distance(closest, target.Position + new Vector3(0f, 1f, 0f));
            if (distance <= 1.35f && projection < nearest)
            {
                nearest = projection;
                hit = target;
            }
        }

        if (hit is null)
        {
            return;
        }

        hit.Health -= 25f;
        if (hit.Health <= 0f)
        {
            shooter.Kills++;
            hit.Deaths++;
            hit.Health = 0f;
            hit.Spawned = false;

            await BroadcastAsync(ServerPacketFactory.Health(hit.Id, hit.Health), null, cancellationToken).ConfigureAwait(false);
            await BroadcastAsync(ServerPacketFactory.Killfeed(shooter.Id, shooter.SelectedItemForDamage, hit.Id), null, cancellationToken).ConfigureAwait(false);
            return;
        }

        await BroadcastAsync(ServerPacketFactory.Health(hit.Id, hit.Health), null, cancellationToken).ConfigureAwait(false);
    }

    private async Task BroadcastServerMessageAsync(string message, CancellationToken cancellationToken)
    {
        await BroadcastAsync(ServerPacketFactory.ServerMessage(message), null, cancellationToken).ConfigureAwait(false);
    }

    private async Task BroadcastAsync(byte[] packet, int? exceptClientId, CancellationToken cancellationToken)
    {
        foreach (ClientSession client in clients.Values)
        {
            if (exceptClientId.HasValue && client.Id == exceptClientId.Value)
            {
                continue;
            }

            if (client.MapLoaded || packet.Length > 8)
            {
                await client.SendAsync(packet, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static string NormalizeName(string value, int id)
    {
        string trimmed = value.Trim();
        return trimmed.Length == 0 ? $"Player{id}" : trimmed;
    }

    private static Vector3 SpawnPoint(int id)
    {
        Vector3[] points =
        {
            new(185f, 26f, 271f),
            new(189f, 26f, 255f),
            new(315f, 26f, 258f),
            new(319f, 26f, 269f)
        };
        return points[Math.Abs(id - 1) % points.Length];
    }

    private static string ResolveMapPath(string mapName)
    {
        string baseDirectory = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDirectory, "maps", $"{mapName}.vxl"),
            Path.Combine(baseDirectory, "..", "..", "..", "maps", $"{mapName}.vxl"),
            Path.Combine(Directory.GetCurrentDirectory(), "maps", $"{mapName}.vxl"),
            Path.Combine(Directory.GetCurrentDirectory(), "AceSquaredCourseworkServer", "maps", $"{mapName}.vxl")
        };

        foreach (string candidate in candidates)
        {
            string fullPath = Path.GetFullPath(candidate);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        throw new FileNotFoundException($"Map file '{mapName}.vxl' was not found.");
    }

    public void Dispose()
    {
        lifetime.Dispose();
    }
}

internal sealed class ClientSession : IAsyncDisposable
{
    private readonly TcpClient tcpClient;
    private readonly CourseworkServer server;
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private readonly List<byte> receiveBuffer = new();
    private NetworkStream? stream;
    private bool disposed;

    public ClientSession(int id, TcpClient tcpClient, CourseworkServer server)
    {
        Id = id;
        this.tcpClient = tcpClient;
        this.server = server;
        stream = tcpClient.GetStream();
        Name = $"Player{id}";
        TeamId = (id - 1) % 2;
        SelectedItem = 4;
    }

    public int Id { get; }
    public string Name { get; set; }
    public bool MapLoaded { get; set; }
    public bool FinishedLoadingPlayers { get; set; }
    public bool Spawned { get; set; }
    public Vector3 Position { get; set; }
    public Quaternion Rotation { get; set; } = Quaternion.Identity;
    public Vector3 LookDirection { get; set; } = new(0f, 0f, 1f);
    public Vector3 Velocity { get; set; }
    public bool Crouching { get; set; }
    public int SelectedItem { get; set; }
    public int SelectedItemForDamage => SelectedItem >= 0 ? SelectedItem : 2;
    public int TeamId { get; set; }
    public float Health { get; set; } = 100f;
    public int Kills { get; set; }
    public int Deaths { get; set; }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        stream ??= tcpClient.GetStream();
        byte[] buffer = new byte[4096];

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
                if (bytesRead <= 0)
                {
                    break;
                }

                receiveBuffer.AddRange(buffer.AsSpan(0, bytesRead).ToArray());
                await ProcessFramesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (SocketException)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Client {Id} error: {ex.Message}");
        }
        finally
        {
            await server.RemoveClientAsync(this).ConfigureAwait(false);
            await DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task SendAsync(byte[] packet, CancellationToken cancellationToken)
    {
        if (stream is null || disposed)
        {
            return;
        }

        await sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(packet.AsMemory(0, packet.Length), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            disposed = true;
        }
        finally
        {
            sendLock.Release();
        }
    }

    private async Task ProcessFramesAsync(CancellationToken cancellationToken)
    {
        while (receiveBuffer.Count >= 4)
        {
            int length = BitConverter.ToInt32(receiveBuffer.GetRange(0, 4).ToArray(), 0);
            if (length <= 0)
            {
                receiveBuffer.RemoveRange(0, 4);
                continue;
            }

            if (receiveBuffer.Count < length + 4)
            {
                return;
            }

            byte[] payload = receiveBuffer.GetRange(4, length).ToArray();
            receiveBuffer.RemoveRange(0, length + 4);
            await server.HandlePacketAsync(this, new PacketReader(payload), cancellationToken).ConfigureAwait(false);
        }
    }

    public ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return ValueTask.CompletedTask;
        }

        disposed = true;
        stream?.Dispose();
        tcpClient.Close();
        sendLock.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal static class ServerPacketFactory
{
    public static byte[] Welcome(int clientId, string version, byte startingClassId, bool isAdmin)
    {
        PacketWriter packet = new((int)ServerPackets.Welcome);
        packet.Write(clientId);
        packet.Write(version);
        packet.Write(startingClassId);
        packet.Write(isAdmin);
        return packet.ToFramedArray();
    }

    public static byte[] MapName(string mapName)
    {
        PacketWriter packet = new((int)ServerPackets.MapNameUsedByServer);
        packet.Write(mapName);
        return packet.ToFramedArray();
    }

    public static byte[] MapHash(byte[] hash)
    {
        PacketWriter packet = new((int)ServerPackets.MapHashUsedByServer);
        packet.Write(hash.Length);
        packet.Write(hash);
        return packet.ToFramedArray();
    }

    public static byte[] MapData(byte[] mapBytes)
    {
        PacketWriter packet = new((int)ServerPackets.MapSend);
        packet.Write(mapBytes.Length);
        packet.Write(mapBytes);
        return packet.ToFramedArray();
    }

    public static byte[] NoUpdatedBlocks()
    {
        PacketWriter packet = new((int)ServerPackets.ChunkOfUpdatedBlocksForNewlyJoinedPlayer);
        packet.Write(-1);
        return packet.ToFramedArray();
    }

    public static byte[] SpawnPlayer(ClientSession client)
    {
        PacketWriter packet = new((int)ServerPackets.SpawnPlayer);
        packet.Write(client.Id);
        packet.Write(client.Name);
        packet.Write(client.Position);
        packet.Write(client.Rotation);
        packet.Write(client.SelectedItem);
        packet.Write(client.TeamId);
        packet.Write(client.Kills);
        packet.Write(client.Deaths);
        return packet.ToFramedArray();
    }

    public static byte[] PlayerPosition(ClientSession client)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerPosition);
        packet.Write(client.Id);
        packet.Write(client.Position);
        packet.Write(client.Velocity);
        return packet.ToFramedArray();
    }

    public static byte[] PlayerRotation(ClientSession client)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerRotation);
        packet.Write(client.Id);
        packet.Write(client.Rotation);
        packet.Write(client.LookDirection);
        packet.Write(client.Crouching);
        return packet.ToFramedArray();
    }

    public static byte[] SelectedItem(int itemId, int clientId)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerSelectedItemChange);
        packet.Write(itemId);
        packet.Write(clientId);
        return packet.ToFramedArray();
    }

    public static byte[] AmmoSimulation(int clientId, Vector3 direction, Vector3 origin, int itemId, Quaternion rotation)
    {
        PacketWriter packet = new((int)ServerPackets.AmmoSimulation);
        packet.Write(clientId);
        packet.Write(direction);
        packet.Write(origin);
        packet.Write(itemId);
        packet.Write(rotation);
        return packet.ToFramedArray();
    }

    public static byte[] MuzzleFlash(int clientId)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerMuzzleFlash);
        packet.Write(clientId);
        return packet.ToFramedArray();
    }

    public static byte[] Chat(int senderId, byte[] message)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerChatMessage);
        packet.Write(senderId);
        packet.Write(message.Length);
        packet.Write(message);
        return packet.ToFramedArray();
    }

    public static byte[] TeamChanged(int clientId, int teamId)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerTeamChangeAcknowledgement);
        packet.Write(clientId);
        packet.Write(teamId);
        return packet.ToFramedArray();
    }

    public static byte[] Animation(int clientId, int animationId)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerAnimationTrigger);
        packet.Write(clientId);
        packet.Write(animationId);
        return packet.ToFramedArray();
    }

    public static byte[] PingAck()
    {
        PacketWriter packet = new((int)ServerPackets.PingMessageAck);
        packet.Write((byte)0);
        return packet.ToFramedArray();
    }

    public static byte[] Health(int clientId, float health)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerHealth);
        packet.Write(clientId);
        packet.Write(health);
        return packet.ToFramedArray();
    }

    public static byte[] Respawn(int clientId, Vector3 position)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerRespawned);
        packet.Write(clientId);
        packet.Write(position);
        return packet.ToFramedArray();
    }

    public static byte[] Killfeed(int shooterId, int weaponId, int killedId)
    {
        PacketWriter packet = new((int)ServerPackets.KillfeedUpdate);
        packet.Write((byte)Math.Clamp(shooterId, 0, 255));
        packet.Write((byte)Math.Clamp(weaponId, 0, 255));
        packet.Write(false);
        packet.Write((byte)Math.Clamp(killedId, 0, 255));
        return packet.ToFramedArray();
    }

    public static byte[] PlayerDisconnected(int clientId)
    {
        PacketWriter packet = new((int)ServerPackets.PlayerDisconnected);
        packet.Write(clientId);
        return packet.ToFramedArray();
    }

    public static byte[] ServerMessage(string message)
    {
        PacketWriter packet = new((int)ServerPackets.ServerMessage);
        packet.Write(message);
        return packet.ToFramedArray();
    }
}

internal sealed class PacketWriter
{
    private readonly List<byte> buffer = new();

    public PacketWriter(int packetId)
    {
        Write(packetId);
    }

    public void Write(byte value) => buffer.Add(value);
    public void Write(byte[] value) => buffer.AddRange(value);
    public void Write(int value) => buffer.AddRange(BitConverter.GetBytes(value));
    public void Write(float value) => buffer.AddRange(BitConverter.GetBytes(value));
    public void Write(bool value) => buffer.AddRange(BitConverter.GetBytes(value));

    public void Write(string value)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        Write(bytes.Length);
        Write(bytes);
    }

    public void Write(Vector3 value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
    }

    public void Write(Quaternion value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
        Write(value.W);
    }

    public byte[] ToFramedArray()
    {
        byte[] payload = buffer.ToArray();
        byte[] framed = new byte[payload.Length + 4];
        BitConverter.GetBytes(payload.Length).CopyTo(framed, 0);
        payload.CopyTo(framed, 4);
        return framed;
    }
}

internal sealed class PacketReader
{
    private readonly byte[] data;
    private int position;

    public PacketReader(byte[] data)
    {
        this.data = data;
    }

    public byte ReadByte() => data[position++];

    public byte[] ReadBytes(int length)
    {
        byte[] value = data.AsSpan(position, length).ToArray();
        position += length;
        return value;
    }

    public int ReadInt()
    {
        int value = BitConverter.ToInt32(data, position);
        position += 4;
        return value;
    }

    public float ReadFloat()
    {
        float value = BitConverter.ToSingle(data, position);
        position += 4;
        return value;
    }

    public bool ReadBool()
    {
        bool value = BitConverter.ToBoolean(data, position);
        position += 1;
        return value;
    }

    public string ReadString()
    {
        int length = ReadInt();
        string value = Encoding.ASCII.GetString(data, position, length);
        position += length;
        return value;
    }

    public Vector3 ReadVector3() => new(ReadFloat(), ReadFloat(), ReadFloat());
    public Quaternion ReadQuaternion() => new(ReadFloat(), ReadFloat(), ReadFloat(), ReadFloat());
}

internal readonly record struct Vector3(float X, float Y, float Z)
{
    public float LengthSquared => X * X + Y * Y + Z * Z;

    public Vector3 Normalized()
    {
        float length = MathF.Sqrt(LengthSquared);
        return length < 0.001f ? new Vector3(0f, 0f, 1f) : new Vector3(X / length, Y / length, Z / length);
    }

    public static Vector3 operator +(Vector3 left, Vector3 right) => new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    public static Vector3 operator -(Vector3 left, Vector3 right) => new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    public static Vector3 operator *(Vector3 left, float scale) => new(left.X * scale, left.Y * scale, left.Z * scale);
    public static float Dot(Vector3 left, Vector3 right) => left.X * right.X + left.Y * right.Y + left.Z * right.Z;
    public static float Distance(Vector3 left, Vector3 right) => MathF.Sqrt((left - right).LengthSquared);
}

internal readonly record struct Quaternion(float X, float Y, float Z, float W)
{
    public static Quaternion Identity => new(0f, 0f, 0f, 1f);
}

internal enum ServerPackets
{
    Welcome = 1,
    SpawnPlayer,
    PlayerPosition,
    PlayerRotation,
    PlayerDisconnected,
    PlayerHealth,
    PlayerRespawned,
    BlockUpdated,
    SimulationState,
    PlayerMuzzleFlash,
    PlayerSelectedItemChange,
    ChunkOfUpdatedBlocksForNewlyJoinedPlayer,
    AmmoSimulation,
    KillfeedUpdate,
    PlayerChatMessage,
    PlayerTeamChangeAcknowledgement,
    PlayerAnimationTrigger,
    MapNameUsedByServer,
    MapSend,
    MapHashUsedByServer,
    ServerMessage,
    PingMessageAck,
    DisconnectReason
}

internal enum ClientPackets
{
    WelcomeReceived = 1,
    PlayerMovement,
    PlayerShoot,
    PlayerEditBlock,
    InputState,
    PlayerPosition,
    PlayerSelectedItemChange,
    PlayerPhysicsShoot,
    PlayerChatMessage,
    TeamChangeRequest,
    PlayerSelectedBlockColorChange,
    PlayerAnimationTrigger,
    ClientHasMap,
    MapLoadingDone,
    LoadedPlayerId,
    CommandWithArgs,
    SelectedClassId,
    ReloadGun,
    PingMessage,
    PingMessageAckAck,
    LoadingUpdatedBlocksDone
}
