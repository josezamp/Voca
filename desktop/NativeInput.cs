using System.Buffers.Binary;
using System.IO;
using System.Text.Json;

namespace Voca;

internal static class NativeInput
{
    public static async Task ReadAsync(Stream input, Func<PlaybackFrame, Task> receive)
    {
        byte[] header = new byte[4];
        while (await input.ReadAsync(header.AsMemory(0, 1)).ConfigureAwait(false) != 0)
        {
            await input.ReadExactlyAsync(header.AsMemory(1)).ConfigureAwait(false);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (length is <= 0 or > 16384) throw new InvalidDataException("Tamaño de mensaje inválido.");
            byte[] payload = new byte[length];
            await input.ReadExactlyAsync(payload).ConfigureAwait(false);
            using var message = JsonDocument.Parse(payload);
            if (PlaybackFrame.Parse(message.RootElement) is { } frame)
                await receive(frame).ConfigureAwait(false);
        }
    }
}
