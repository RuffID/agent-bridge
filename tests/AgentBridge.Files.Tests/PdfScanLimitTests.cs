using System.Buffers.Binary;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace AgentBridge.Files.Tests;

/// <summary>Проверяет размеры и суммарный объём сканов PDF по фактическим вызовам обработчика.</summary>
public class PdfScanLimitTests
{
    /// <summary>Ровно 10 миллионов пикселей допустимы, дополнительная строка пикселей уже нет.</summary>
    [Fact]
    public void ChecksPixelCountBeforeDeliveringScan()
    {
        // Arrange
        byte[] allowed = GrayJpeg(4000, 2500);
        byte[] excess = GrayJpeg(4000, 2501);
        byte[] pdf = Scans(excess, allowed);
        List<(int Page, string Mime, byte[] Bytes)> received = [];

        // Act
        FileReport report = FileInspector.Inspect("pixels.pdf", pdf, TestContext.Current.CancellationToken,
            (page, mime, bytes) => received.Add((page, mime, bytes)));

        // Assert
        (int page, string mime, byte[] bytes) = Assert.Single(received);
        Assert.Equal(2, page);
        Assert.Equal("image/jpeg", mime);
        Assert.Equal(allowed, bytes);
        Assert.Equal(new FilePart("pixels.pdf", "PDF", "[Страница 2, вложенное изображение 1]", true),
            Assert.Single(report.Parts));
    }

    /// <summary>Остаток бюджета допускает точное заполнение после пропуска изображения на байт больше.</summary>
    [Fact]
    public void EnforcesCombinedEightMiB()
    {
        // Arrange
        const int LIMIT = 8 * 1024 * 1024;
        const int REMAINING = 4096;
        byte[] pdf = Scans(GrayJpeg(8, 8, LIMIT - REMAINING), GrayJpeg(8, 8, REMAINING + 1), GrayJpeg(8, 8, REMAINING));
        List<(int Page, int Length)> received = [];

        // Act
        FileReport report = FileInspector.Inspect("bytes.pdf", pdf, TestContext.Current.CancellationToken,
            (page, _, bytes) => received.Add((page, bytes.Length)));

        // Assert
        Assert.Equal([(1, LIMIT - REMAINING), (3, REMAINING)], received);
        Assert.True(Assert.Single(report.Parts).Truncated);
        Assert.DoesNotContain("Страница 2", report.Text);
        Assert.Contains("[Страница 3, вложенное изображение 2]", report.Text);
    }

    /// <summary>Встраивает на каждую страницу один JPEG без перекодирования.</summary>
    private static byte[] Scans(params byte[][] images)
    {
        using PdfDocumentBuilder builder = new();

        foreach (byte[] image in images)
        {
            builder.AddPage(200, 200).AddJpeg(image, new PdfRectangle(0, 0, 200, 200));
        }

        return builder.Build();
    }

    /// <summary>Создаёт серый JPEG с нулевыми коэффициентами блоков 8×8 и необязательным точным размером.</summary>
    private static byte[] GrayJpeg(ushort width, ushort height, int size = 0)
    {
        using MemoryStream data = new();

        data.Write([0xFF, 0xD8, 0xFF, 0xDB, 0, 67, 0]);
        data.Write(Enumerable.Repeat((byte)1, 64).ToArray());
        data.Write([0xFF, 0xC0, 0, 11, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
            1, 1, 0x11, 0]);

        // Обе таблицы Хаффмана используют один однобитовый код: нулевая разность DC и конец блока AC.
        data.Write([0xFF, 0xC4, 0, 38, 0, 1]);
        data.Write(new byte[16]);
        data.Write([0x10, 1]);
        data.Write(new byte[16]);

        int blocks = ((width + 7) / 8) * ((height + 7) / 8);
        byte[] scan = new byte[(blocks + 3) / 4];
        int unusedBits = scan.Length * 8 - blocks * 2;
        scan[^1] = (byte)((1 << unusedBits) - 1);

        ReadOnlySpan<byte> start = [0xFF, 0xDA, 0, 8, 1, 1, 0, 0, 63, 0];
        if (size > 0)
        {
            int padding = size - (int)data.Length - start.Length - scan.Length - 2;
            WriteComments(data, padding);
        }

        data.Write(start);
        data.Write(scan);
        data.Write([0xFF, 0xD9]);

        return data.ToArray();
    }

    /// <summary>Заполняет заданный объём сегментами комментариев JPEG без увеличения разрешения.</summary>
    private static void WriteComments(Stream data, int remaining)
    {
        byte[] segment = new byte[65536];
        segment[0] = 0xFF;
        segment[1] = 0xFE;

        while (remaining > 0)
        {
            int length = Math.Min(segment.Length, remaining);
            if (remaining - length is > 0 and < 4)
            {
                length -= 4;
            }

            ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);
            BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(length - 2));
            data.Write(segment, 0, length);
            remaining -= length;
        }
    }
}
