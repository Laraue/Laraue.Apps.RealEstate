namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// 64 bits that stay almost the same when a photo is resized or saved again (dHash): each bit says whether a cell
/// of a 9x8 gray copy of the photo is brighter than the next one in its row.
/// </summary>
public static class PhotoFingerprint
{
    /// <summary>
    /// The photo has nothing to compare: it is blank, no longer exists or is not an image.
    /// </summary>
    public const long None = 0;

    private const int Columns = 9;
    private const int Rows = 8;

    /// <summary>
    /// The fingerprint of an image stored as interleaved RGB bytes.
    /// </summary>
    public static long Calculate(byte[] rgb, int width, int height)
    {
        var cells = PillowResize.Resize(rgb, width, height, Columns, Rows);
        var bits = 0UL;
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns - 1; column++)
            {
                var cell = row * Columns + column;
                bits = bits << 1 | (Brightness(cells, cell) > Brightness(cells, cell + 1) ? 1UL : 0);
            }
        }

        return unchecked((long)bits);
    }

    private static int Brightness(byte[] rgb, int cell)
    {
        return rgb[cell * 3] * 299 + rgb[cell * 3 + 1] * 587 + rgb[cell * 3 + 2] * 114;
    }
}
