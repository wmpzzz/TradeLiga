using TradeLiga.Models;

namespace TradeLiga.Services;

public static class LotPhotoReader
{
    public const int Limit = 5;
    public const int MaxBytes = UploadedImage.MaxBytes;
    public const int RequestLimit = Limit * MaxBytes + 1024 * 1024;

    public static List<LotPhoto> Read(List<IFormFile> files, int existingCount)
    {
        if (files.Count > Limit - existingCount)
            throw new InvalidDataException("У одного лота может быть до пяти изображений.");

        var photos = new List<LotPhoto>();
        foreach (var file in files)
        {
            using var image = UploadedImage.Read(file);
            photos.Add(new LotPhoto
            {
                Position = existingCount + photos.Count + 1,
                Picture = image.EncodeJpeg(1600),
                Thumbnail = image.EncodeJpeg(480)
            });
        }
        return photos;
    }

}
