using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using KeytShop.Backend.WebApi.Settings;
using Microsoft.Extensions.Options;

namespace KeytShop.Backend.WebApi.Services;

public interface ICloudinaryService
{
    Task<string> UploadImageAsync(Stream stream, string fileName);
    Task<List<string>> UploadImagesAsync(List<IFormFile> files);
    Task DeleteImageAsync(string publicId);
}

public class CloudinaryService : ICloudinaryService
{
    private readonly Cloudinary _cloudinary;

    public CloudinaryService(IOptions<CloudinarySettings> settings)
    {
        var account = new Account(
            settings.Value.CloudName,
            settings.Value.ApiKey,
            settings.Value.ApiSecret
        );
        _cloudinary = new Cloudinary(account);
    }

    public async Task<string> UploadImageAsync(Stream stream, string fileName)
    {
        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, stream),
            Folder = "taphoakeyt" // Matches your probable node configuration? Or just root.
        };

        var uploadResult = await _cloudinary.UploadAsync(uploadParams);
        return uploadResult.SecureUrl.ToString();
    }

    public async Task<List<string>> UploadImagesAsync(List<IFormFile> files)
    {
        var urls = new List<string>();
        foreach (var file in files)
        {
            if (file.Length > 0)
            {
                using var stream = file.OpenReadStream();
                var url = await UploadImageAsync(stream, file.FileName);
                urls.Add(url);
            }
        }
        return urls;
    }

    public async Task DeleteImageAsync(string publicId)
    {
        var deleteParams = new DeletionParams(publicId);
        await _cloudinary.DestroyAsync(deleteParams);
    }
}
