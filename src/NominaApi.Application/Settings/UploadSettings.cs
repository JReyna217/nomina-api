namespace NominaApi.Application.Settings;

public sealed class UploadSettings
{
    public const string SectionName = "UploadSettings";

    public int MaxFileSizeKb { get; set; } = 512;
    public int MaxFilesPerBatch { get; set; } = 50;
}
