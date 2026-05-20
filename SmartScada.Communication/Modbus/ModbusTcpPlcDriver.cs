using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Configuration;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Modbus;

public sealed class ModbusTcpPlcDriver : IPlcBatchDriver, IDisposable
{
    private readonly string host;
    private readonly int port;
    private readonly int timeoutMs;
    private readonly SemaphoreSlim ioLock = new(1, 1);
    private TcpClient? client;
    private NetworkStream? stream;
    private ushort transactionId;

    public ModbusTcpPlcDriver(PlcDeviceOptions options)
    {
        DeviceId = new DeviceId(options.DeviceId);
        host = options.Host;
        port = options.Port;
        timeoutMs = options.TimeoutMs <= 0 ? 1000 : options.TimeoutMs;
    }

    public DeviceId DeviceId { get; }
    public string Protocol => "ModbusTcp";
    public bool IsConnected => client?.Connected == true && stream is not null;
    public int MaxBatchSize => 120;

    public async Task<Result> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await ioLock.WaitAsync(cancellationToken);
        try
        {
            CloseClient();

            client = new TcpClient
            {
                NoDelay = true,
                SendTimeout = timeoutMs,
                ReceiveTimeout = timeoutMs
            };

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            await client.ConnectAsync(host, port, timeoutCts.Token);
            stream = client.GetStream();
            return Result.Success();
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or IOException)
        {
            CloseClient();
            return Result.Failure($"Modbus TCP connect failed: {ex.Message}");
        }
        finally
        {
            ioLock.Release();
        }
    }

    public Task<Result> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        CloseClient();
        return Task.FromResult(Result.Success());
    }

    public async Task<PlcReadResult> ReadAsync(
        PlcAddress address,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
            return PlcReadResult.Failure(address, "Modbus TCP driver is not connected.", TagQuality.Bad);

        await ioLock.WaitAsync(cancellationToken);
        try
        {
            var function = GetReadFunction(address);
            var quantity = GetReadQuantity(address);
            var response = await SendRequestAsync(
                address,
                function,
                BuildReadPayload(address.Start, quantity),
                cancellationToken);

            if (response.IsFailure || response.Payload is null)
                return PlcReadResult.Failure(address, response.Error ?? "Modbus read failed.", TagQuality.Bad);

            var value = DecodeValue(address, response.Payload);
            return PlcReadResult.Success(address, value);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            CloseClient();
            return PlcReadResult.Failure(address, $"Modbus read failed: {ex.Message}", TagQuality.Bad);
        }
        finally
        {
            ioLock.Release();
        }
    }

    public async Task<PlcWriteResult> WriteAsync(
        PlcAddress address,
        object? value,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
            return PlcWriteResult.Failure(address, value, "Modbus TCP driver is not connected.", TagQuality.Bad);

        await ioLock.WaitAsync(cancellationToken);
        try
        {
            var request = BuildWriteRequest(address, value);
            if (request.IsFailure || request.Payload is null)
                return PlcWriteResult.Failure(address, value, request.Error ?? "Invalid Modbus write request.");

            var response = await SendRequestAsync(address, request.FunctionCode, request.Payload, cancellationToken);
            if (response.IsFailure)
                return PlcWriteResult.Failure(address, value, response.Error ?? "Modbus write failed.", TagQuality.Bad);

            return PlcWriteResult.Success(address, value);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            CloseClient();
            return PlcWriteResult.Failure(address, value, $"Modbus write failed: {ex.Message}", TagQuality.Bad);
        }
        finally
        {
            ioLock.Release();
        }
    }

    public async Task<IReadOnlyList<PlcReadResult>> ReadBatchAsync(
        IReadOnlyList<PlcAddress> addresses,
        CancellationToken cancellationToken = default)
    {
        var results = new List<PlcReadResult>(addresses.Count);

        foreach (var address in addresses)
            results.Add(await ReadAsync(address, cancellationToken));

        return results;
    }

    public async Task<IReadOnlyList<PlcWriteResult>> WriteBatchAsync(
        IReadOnlyDictionary<PlcAddress, object?> values,
        CancellationToken cancellationToken = default)
    {
        var results = new List<PlcWriteResult>(values.Count);

        foreach (var item in values)
            results.Add(await WriteAsync(item.Key, item.Value, cancellationToken));

        return results;
    }

    public void Dispose()
    {
        CloseClient();
        ioLock.Dispose();
    }

    private async Task<ModbusResponse> SendRequestAsync(
        PlcAddress address,
        byte functionCode,
        byte[] payload,
        CancellationToken cancellationToken)
    {
        if (stream is null)
            return ModbusResponse.Failure("Modbus stream is not available.");

        var request = BuildApplicationDataUnit(address, functionCode, payload);
        await stream.WriteAsync(request, cancellationToken);
        await stream.FlushAsync(cancellationToken);

        var header = await ReadExactAsync(7, cancellationToken);
        var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
        if (length == 0)
            return ModbusResponse.Failure("Invalid Modbus response length.");

        var pdu = await ReadExactAsync(length - 1, cancellationToken);
        if (pdu.Length == 0)
            return ModbusResponse.Failure("Empty Modbus response PDU.");

        var responseFunction = pdu[0];
        if (responseFunction == functionCode + ModbusFunctionCode.ExceptionOffset)
        {
            var exceptionCode = pdu.Length > 1 ? pdu[1] : (byte)0;
            return ModbusResponse.Failure(GetExceptionMessage(exceptionCode));
        }

        if (responseFunction != functionCode)
            return ModbusResponse.Failure($"Unexpected Modbus function code: {responseFunction}.");

        return ModbusResponse.Success(pdu[1..]);
    }

    private byte[] BuildApplicationDataUnit(PlcAddress address, byte functionCode, byte[] payload)
    {
        var request = new byte[7 + 1 + payload.Length];
        var id = unchecked(++transactionId);

        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), id);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4, 2), (ushort)(2 + payload.Length));
        request[6] = GetUnitId(address);
        request[7] = functionCode;
        payload.CopyTo(request.AsSpan(8));

        return request;
    }

    private async Task<byte[]> ReadExactAsync(int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        var offset = 0;

        while (offset < count)
        {
            if (stream is null)
                throw new IOException("Modbus stream is closed.");

            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset), cancellationToken);
            if (read == 0)
                throw new IOException("Modbus remote endpoint closed the connection.");

            offset += read;
        }

        return buffer;
    }

    private static byte[] BuildReadPayload(int start, ushort quantity)
    {
        var payload = new byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0, 2), (ushort)start);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(2, 2), quantity);
        return payload;
    }

    private static ModbusWriteRequest BuildWriteRequest(PlcAddress address, object? value)
    {
        if (address.Area == ModbusArea.Coil)
        {
            var payload = new byte[4];
            BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0, 2), (ushort)address.Start);
            BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(2, 2), ConvertToBool(value) ? (ushort)0xFF00 : (ushort)0x0000);
            return ModbusWriteRequest.Success(ModbusFunctionCode.WriteSingleCoil, payload);
        }

        if (address.Area != ModbusArea.HoldingRegister)
            return ModbusWriteRequest.Failure($"Modbus area '{address.Area}' is read-only or unsupported for write.");

        var data = EncodeValue(address, value);
        if (data.Length == 2)
        {
            var payload = new byte[4];
            BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0, 2), (ushort)address.Start);
            data.CopyTo(payload.AsSpan(2));
            return ModbusWriteRequest.Success(ModbusFunctionCode.WriteSingleRegister, payload);
        }

        var multiplePayload = new byte[5 + data.Length];
        BinaryPrimitives.WriteUInt16BigEndian(multiplePayload.AsSpan(0, 2), (ushort)address.Start);
        BinaryPrimitives.WriteUInt16BigEndian(multiplePayload.AsSpan(2, 2), (ushort)(data.Length / 2));
        multiplePayload[4] = (byte)data.Length;
        data.CopyTo(multiplePayload.AsSpan(5));

        return ModbusWriteRequest.Success(ModbusFunctionCode.WriteMultipleRegisters, multiplePayload);
    }

    private static byte GetReadFunction(PlcAddress address) =>
        address.Area switch
        {
            ModbusArea.Coil => ModbusFunctionCode.ReadCoils,
            ModbusArea.DiscreteInput => ModbusFunctionCode.ReadDiscreteInputs,
            ModbusArea.HoldingRegister => ModbusFunctionCode.ReadHoldingRegisters,
            ModbusArea.InputRegister => ModbusFunctionCode.ReadInputRegisters,
            _ => throw new InvalidOperationException($"Unsupported Modbus area '{address.Area}'.")
        };

    private static ushort GetReadQuantity(PlcAddress address)
    {
        if (address.Area is ModbusArea.Coil or ModbusArea.DiscreteInput)
            return 1;

        return address.DataSize > 0 ? address.DataSize : (ushort)1;
    }

    private static object? DecodeValue(PlcAddress address, byte[] payload)
    {
        if (address.Area is ModbusArea.Coil or ModbusArea.DiscreteInput)
            return payload.Length > 1 && (payload[1] & 0x01) == 0x01;

        if (payload.Length == 0)
            return null;

        var byteCount = payload[0];
        var data = payload.Skip(1).Take(byteCount).ToArray();

        if (address.Bit.HasValue && data.Length >= 2)
        {
            var register = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(0, 2));
            return (register & (1 << address.Bit.Value)) != 0;
        }

        data = ApplyByteOrder(data, address.ByteOrder);

        return address.DataType switch
        {
            TagDataType.Bool => data.Length >= 2 && BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(0, 2)) != 0,
            TagDataType.Int16 => BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(0, 2)),
            TagDataType.Int32 => BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(0, 4)),
            TagDataType.Float32 => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(0, 4))),
            TagDataType.Float64 => BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(data.AsSpan(0, 8))),
            TagDataType.String => Encoding.ASCII.GetString(data).TrimEnd('\0', ' '),
            TagDataType.DateTime => DateTimeOffset.FromUnixTimeSeconds(BinaryPrimitives.ReadInt64BigEndian(data.AsSpan(0, 8))).UtcDateTime,
            _ => null
        };
    }

    private static byte[] EncodeValue(PlcAddress address, object? value)
    {
        var data = address.DataType switch
        {
            TagDataType.Bool => EncodeUInt16(ConvertToBool(value) ? (ushort)1 : (ushort)0),
            TagDataType.Int16 => EncodeInt16(Convert.ToInt16(value, CultureInfo.InvariantCulture)),
            TagDataType.Int32 => EncodeInt32(Convert.ToInt32(value, CultureInfo.InvariantCulture)),
            TagDataType.Float32 => EncodeFloat32(Convert.ToSingle(value, CultureInfo.InvariantCulture)),
            TagDataType.Float64 => EncodeFloat64(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
            TagDataType.String => EncodeString(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, address.DataSize),
            TagDataType.DateTime => EncodeInt64(new DateTimeOffset(Convert.ToDateTime(value, CultureInfo.InvariantCulture)).ToUnixTimeSeconds()),
            _ => Array.Empty<byte>()
        };

        return ApplyByteOrder(data, address.ByteOrder);
    }

    private static byte[] EncodeUInt16(ushort value)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(data, value);
        return data;
    }

    private static byte[] EncodeInt16(short value)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteInt16BigEndian(data, value);
        return data;
    }

    private static byte[] EncodeInt32(int value)
    {
        var data = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(data, value);
        return data;
    }

    private static byte[] EncodeInt64(long value)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(data, value);
        return data;
    }

    private static byte[] EncodeFloat32(float value) => EncodeInt32(BitConverter.SingleToInt32Bits(value));

    private static byte[] EncodeFloat64(double value) => EncodeInt64(BitConverter.DoubleToInt64Bits(value));

    private static byte[] EncodeString(string value, ushort registerCount)
    {
        var byteCount = Math.Max(1, (int)registerCount) * 2;
        var data = new byte[byteCount];
        Encoding.ASCII.GetBytes(value, data);
        return data;
    }

    private static byte[] ApplyByteOrder(byte[] data, PlcByteOrder byteOrder)
    {
        var result = data.ToArray();

        if (byteOrder is PlcByteOrder.LittleEndian)
        {
            Array.Reverse(result);
            return result;
        }

        if (byteOrder is PlcByteOrder.ByteSwap or PlcByteOrder.WordAndByteSwap)
        {
            for (var i = 0; i + 1 < result.Length; i += 2)
                (result[i], result[i + 1]) = (result[i + 1], result[i]);
        }

        if (byteOrder is PlcByteOrder.WordSwap or PlcByteOrder.WordAndByteSwap)
        {
            for (var i = 0; i + 3 < result.Length; i += 4)
            {
                (result[i], result[i + 2]) = (result[i + 2], result[i]);
                (result[i + 1], result[i + 3]) = (result[i + 3], result[i + 1]);
            }
        }

        return result;
    }

    private static bool ConvertToBool(object? value) =>
        value switch
        {
            bool b => b,
            string s when bool.TryParse(s, out var parsed) => parsed,
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed != 0,
            int i => i != 0,
            short s => s != 0,
            long l => l != 0,
            _ => Convert.ToBoolean(value, CultureInfo.InvariantCulture)
        };

    private static byte GetUnitId(PlcAddress address) => (byte)(address.DbNumber ?? 1);

    private static string GetExceptionMessage(byte exceptionCode) =>
        exceptionCode switch
        {
            1 => "Modbus illegal function.",
            2 => "Modbus illegal data address.",
            3 => "Modbus illegal data value.",
            4 => "Modbus slave device failure.",
            5 => "Modbus acknowledge.",
            6 => "Modbus slave device busy.",
            10 => "Modbus gateway path unavailable.",
            11 => "Modbus gateway target failed to respond.",
            _ => $"Modbus exception code {exceptionCode}."
        };

    private void CloseClient()
    {
        stream?.Dispose();
        client?.Dispose();
        stream = null;
        client = null;
    }

    private sealed class ModbusResponse
    {
        private ModbusResponse(bool isSuccess, byte[]? payload, string? error)
        {
            IsSuccess = isSuccess;
            Payload = payload;
            Error = error;
        }

        public bool IsSuccess { get; }
        public bool IsFailure => !IsSuccess;
        public byte[]? Payload { get; }
        public string? Error { get; }

        public static ModbusResponse Success(byte[] payload) => new(true, payload, null);
        public static ModbusResponse Failure(string error) => new(false, null, error);
    }

    private sealed class ModbusWriteRequest
    {
        private ModbusWriteRequest(bool isSuccess, byte functionCode, byte[]? payload, string? error)
        {
            IsSuccess = isSuccess;
            FunctionCode = functionCode;
            Payload = payload;
            Error = error;
        }

        public bool IsSuccess { get; }
        public bool IsFailure => !IsSuccess;
        public byte FunctionCode { get; }
        public byte[]? Payload { get; }
        public string? Error { get; }

        public static ModbusWriteRequest Success(byte functionCode, byte[] payload) => new(true, functionCode, payload, null);
        public static ModbusWriteRequest Failure(string error) => new(false, 0, null, error);
    }
}
