
namespace AdminApi.Models;

public class TopBanner
{
    public string BannerMediaId { get; set; } = "";
    public string BannerMediaName { get; set; } = "";
    public string BannerMediaType { get; set; } = "";
    public string? BannerMediaCategory { get; set; }

    public string BannerBucketName { get; set; } = "";
    public string BannerFileName { get; set; } = "";
    public string BannerFilePath { get; set; } = "";
    public string? BannerFileUrl { get; set; }

    public string? BannerFileExtension { get; set; }
    public string? BannerMimeType { get; set; }
    public long? BannerFileSize { get; set; }

    // Video thumbnail information
    public string? BannerThumbnailMediaName { get; set; }
    public string? BannerThumbnailMediaType { get; set; }
    public string? BannerThumbnailBucketName { get; set; }
    public string? BannerThumbnailFileName { get; set; }
    public string? BannerThumbnailFilePath { get; set; }
    public string? BannerThumbnailFileUrl { get; set; }
    public string? BannerThumbnailFileExtension { get; set; }
    public string? BannerThumbnailMimeType { get; set; }

    public string? BannerDeepLinkType { get; set; }
    public string? BannerDeepLinkUrl { get; set; }

    public int? BannerDisplayOrder { get; set; }

    public DateTime? BannerStartDate { get; set; }
    public DateTime? BannerEndDate { get; set; }

    public bool BannerStatus { get; set; }

    public string? BannerCreatedBy { get; set; }
    public DateTime? BannerCreatedOn { get; set; }

    public string? BannerUpdatedBy { get; set; }
    public DateTime? BannerUpdatedOn { get; set; }
}

public class UpdateTopBannerRequest
{
    public string BannerMediaName { get; set; } = "";
    public string? BannerMediaCategory { get; set; }

    public string? BannerDeepLinkType { get; set; }
    public string? BannerDeepLinkUrl { get; set; }

    public DateTime? BannerStartDate { get; set; }
    public DateTime? BannerEndDate { get; set; }
}

public class UpdateBannerStatusRequest
{
    public bool BannerStatus { get; set; }
}

public class UpdateBannerOrderRequest
{
    public List<BannerOrderItem> Items { get; set; } = [];
}

public class BannerOrderItem
{
    public string BannerMediaId { get; set; } = "";
    public int? DisplayOrder { get; set; }
}
