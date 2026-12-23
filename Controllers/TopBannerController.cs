
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using AdminApi.Models;
using AdminApi.Services;

using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace AdminApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class TopBannerController : ControllerBase
    {
        private readonly DbService _db;
        private readonly SupabaseStorageService _storage;
        private readonly MediaCompressionService _compression;

        private const string ImageBucket = "assets";
        private const string ImageFolder = "top-banner";

        private const string VideoBucket = "media";
        private const string VideoFolder = "topBanners";

        private const string ThumbnailBucket = "media";
        private const string ThumbnailFolder = "topBanners/thumbnails";

        private const long MaxImageSize = 10 * 1024 * 1024;
        private const long MaxVideoSize = 150 * 1024 * 1024;
        private const long MaxThumbnailSize = 5 * 1024 * 1024;

        private const long MaxRequestSize =
            MaxVideoSize + MaxThumbnailSize + (1024 * 1024);

        private static readonly HashSet<string> ImageExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

        private static readonly HashSet<string> VideoExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ".mp4", ".mov", ".webm"
            };

        public TopBannerController(
            DbService db,
            SupabaseStorageService storage,
            MediaCompressionService compression)
        {
            _db = db;
            _storage = storage;
            _compression = compression;
        }

        private string CurrentUser =>
            User.Identity?.Name
            ?? User.FindFirst("username")?.Value
            ?? "System";

        // =====================================================
        // COMMON SELECT QUERY
        // =====================================================

        private const string SelectSql = @"
            SELECT
                ""bannerMediaId"",
                ""bannerMediaName"",
                ""bannerMediaType"",
                ""bannerMediaCategory"",
                ""bannerBucketName"",
                ""bannerFileName"",
                ""bannerFilePath"",
                ""bannerFileUrl"",
                ""bannerFileExtension"",
                ""bannerMimeType"",
                ""bannerFileSize"",

                ""bannerThumbnailMediaName"",
                ""bannerThumbnailMediaType"",
                ""bannerThumbnailBucketName"",
                ""bannerThumbnailFileName"",
                ""bannerThumbnailFilePath"",
                ""bannerThumbnailFileUrl"",
                ""bannerThumbnailFileExtension"",
                ""bannerThumbnailMimeType"",

                ""bannerDeepLinkType"",
                ""bannerDeepLinkUrl"",
                ""bannerDisplayOrder"",
                ""bannerStartDate"",
                ""bannerEndDate"",
                ""bannerStatus"",
                ""bannerCreatedBy"",
                ""bannerCreatedOn"",
                ""bannerUpdatedBy"",
                ""bannerUpdatedOn""

            FROM public.topbanner";

        // =====================================================
        // GET: api/topbanner
        // GET ALL BANNERS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var sql = SelectSql + @"
                    ORDER BY
                        ""bannerDisplayOrder"" ASC NULLS LAST,
                        ""bannerCreatedOn"" DESC";

                var result = await connection.QueryAsync<TopBanner>(
                    new CommandDefinition(
                        sql,
                        cancellationToken: ct));

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to retrieve banners.",
                    error = ex.Message
                });
            }
        }


        // =====================================================
        // GET: api/topbanner/active
        // GET ALL ACTIVE IMAGES AND VIDEOS
        // =====================================================

        [HttpGet("active")]
        public async Task<IActionResult> GetAllActive(
            CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var sql = SelectSql + @"
            WHERE ""bannerStatus"" = TRUE
            ORDER BY
                ""bannerDisplayOrder"" ASC NULLS LAST,
                ""bannerCreatedOn"" DESC";

                var result = await connection.QueryAsync<TopBanner>(
                    new CommandDefinition(
                        sql,
                        cancellationToken: ct));

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to retrieve active banners.",
                    error = ex.Message
                });
            }
        }



        // =====================================================
        // GET: api/topbanner/inactive
        // GET ALL ACTIVE IMAGES AND VIDEOS
        // =====================================================

        [HttpGet("inactive")]
        public async Task<IActionResult> GetAllInactive(
            CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var sql = SelectSql + @"
            WHERE ""bannerStatus"" = FALSE
            ORDER BY
                ""bannerDisplayOrder"" ASC NULLS LAST,
                ""bannerCreatedOn"" DESC";

                var result = await connection.QueryAsync<TopBanner>(
                    new CommandDefinition(
                        sql,
                        cancellationToken: ct));

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to retrieve Inactive banners.",
                    error = ex.Message
                });
            }
        }





        // =====================================================
        // GET: api/topbanner/{id}
        // GET BANNER BY ID
        // =====================================================

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(
            string id,
            CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var result =
                    await connection.QueryFirstOrDefaultAsync<TopBanner>(
                        new CommandDefinition(
                            SelectSql + @" WHERE ""bannerMediaId"" = @Id",
                            new { Id = id },
                            cancellationToken: ct));

                if (result == null)
                    return NotFound(new
                    {
                        message = "Banner not found."
                    });

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to retrieve banner.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // POST: api/topbanner/upload
        //
        // IMAGE:
        //   file
        //   bannerMediaName
        //
        // VIDEO:
        //   file
        //   bannerMediaName
        //   thumbnailFile
        //   bannerThumbnailMediaName
        // =====================================================

        [HttpPost("upload")]
        [RequestSizeLimit(MaxRequestSize)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Upload(
            IFormFile? file,
            [FromForm] string bannerMediaName,
            IFormFile? thumbnailFile,
            [FromForm] string? bannerThumbnailMediaName,

            [FromForm] string? bannerMediaCategory,
            [FromForm] string? bannerDeepLinkType,
            [FromForm] string? bannerDeepLinkUrl,
            [FromForm] DateTime? bannerStartDate,
            [FromForm] DateTime? bannerEndDate,
            CancellationToken ct)
        {
            string? uploadedOriginalBucket = null;
            string? uploadedOriginalPath = null;

            string? uploadedThumbnailBucket = null;
            string? uploadedThumbnailPath = null;

            try
            {
                // -------------------------------------------------
                // 1. BASIC VALIDATION
                // -------------------------------------------------

                if (file == null || file.Length == 0)
                {
                    return BadRequest(new
                    {
                        message = "Please select an image or video file."
                    });
                }

                if (string.IsNullOrWhiteSpace(bannerMediaName))
                {
                    return BadRequest(new
                    {
                        message = "Banner name is required."
                    });
                }

                if (bannerMediaName.Trim().Length > 250)
                {
                    return BadRequest(new
                    {
                        message = "Banner name cannot exceed 250 characters."
                    });
                }

                if (bannerStartDate.HasValue &&
                    bannerEndDate.HasValue &&
                    bannerEndDate < bannerStartDate)
                {
                    return BadRequest(new
                    {
                        message = "End date cannot be earlier than start date."
                    });
                }

                // -------------------------------------------------
                // 2. DETERMINE ORIGINAL FILE TYPE
                // -------------------------------------------------

                var extension = Path.GetExtension(file.FileName)
                    .ToLowerInvariant();

                bool isImage = ImageExtensions.Contains(extension);
                bool isVideo = VideoExtensions.Contains(extension);

                if (!isImage && !isVideo)
                {
                    return BadRequest(new
                    {
                        message = "Supported formats: JPG, JPEG, PNG, WEBP, MP4, MOV and WEBM."
                    });
                }

                if (isImage && file.Length > MaxImageSize)
                {
                    return BadRequest(new
                    {
                        message = "Maximum image size is 10 MB."
                    });
                }

                if (isVideo && file.Length > MaxVideoSize)
                {
                    return BadRequest(new
                    {
                        message = "Maximum video size is 150 MB."
                    });
                }

                // -------------------------------------------------
                // 3. VIDEO THUMBNAIL VALIDATION
                //
                // Validate everything before uploading original
                // video, to avoid unnecessary storage objects.
                // -------------------------------------------------

                string? thumbnailExtension = null;
                string? thumbnailFileName = null;
                string? thumbnailPath = null;
                string? thumbnailMimeType = null;
                string? thumbnailPublicUrl = null;
                string? thumbnailMediaName = null;

                byte[]? thumbnailBytes = null;

                if (isVideo)
                {
                    if (thumbnailFile == null ||
                        thumbnailFile.Length == 0)
                    {
                        return BadRequest(new
                        {
                            message = "Thumbnail image is required for video uploads."
                        });
                    }

                    if (string.IsNullOrWhiteSpace(
                        bannerThumbnailMediaName))
                    {
                        return BadRequest(new
                        {
                            message = "Thumbnail image name is required for video uploads."
                        });
                    }

                    thumbnailMediaName =
                        Path.GetFileNameWithoutExtension(
                            bannerThumbnailMediaName.Trim());

                    if (string.IsNullOrWhiteSpace(thumbnailMediaName))
                    {
                        return BadRequest(new
                        {
                            message = "Please provide a valid thumbnail image name."
                        });
                    }

                    if (thumbnailMediaName.Length > 250)
                    {
                        return BadRequest(new
                        {
                            message = "Thumbnail image name cannot exceed 250 characters."
                        });
                    }

                    // Prevent path traversal and unsafe filename characters.
                    if (thumbnailMediaName.IndexOfAny(
                        Path.GetInvalidFileNameChars()) >= 0 ||
                        thumbnailMediaName.Contains('/') ||
                        thumbnailMediaName.Contains('\\'))
                    {
                        return BadRequest(new
                        {
                            message = "Thumbnail image name contains invalid characters."
                        });
                    }

                    thumbnailExtension =
                        Path.GetExtension(thumbnailFile.FileName)
                            .ToLowerInvariant();

                    if (!ImageExtensions.Contains(thumbnailExtension))
                    {
                        return BadRequest(new
                        {
                            message = "Thumbnail must be JPG, JPEG, PNG or WEBP."
                        });
                    }

                    if (thumbnailFile.Length > MaxThumbnailSize)
                    {
                        return BadRequest(new
                        {
                            message = "Maximum thumbnail image size is 5 MB."
                        });
                    }

                    // Read thumbnail before uploading original video.
                    thumbnailBytes =
                        new byte[checked((int)thumbnailFile.Length)];

                    await using (var thumbnailStream =
                        thumbnailFile.OpenReadStream())
                    {
                        await thumbnailStream.ReadExactlyAsync(
                            thumbnailBytes,
                            ct);
                    }

                    thumbnailFileName =
                        $"{thumbnailMediaName}{thumbnailExtension}";

                    thumbnailPath =
                        $"{ThumbnailFolder}/{thumbnailFileName}";

                    thumbnailMimeType =
                        GetMimeType(thumbnailExtension);
                }
                else if (thumbnailFile != null &&
                         thumbnailFile.Length > 0)
                {
                    return BadRequest(new
                    {
                        message = "Thumbnail upload is only applicable to video banners."
                    });
                }

                // -------------------------------------------------
                // 4. VALIDATE DEEP LINK
                // -------------------------------------------------

                var deepLinkType =
                    string.IsNullOrWhiteSpace(bannerDeepLinkType)
                    ? "None"
                    : bannerDeepLinkType.Trim();

                if (!new[] { "None", "Internal", "External" }
                    .Contains(
                        deepLinkType,
                        StringComparer.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Invalid deep-link type."
                    });
                }

                if (deepLinkType.Equals(
                    "None",
                    StringComparison.OrdinalIgnoreCase))
                {
                    bannerDeepLinkUrl = null;
                }

                // -------------------------------------------------
                // 5. READ ORIGINAL FILE
                // -------------------------------------------------

                var bytes =
                    new byte[checked((int)file.Length)];

                await using (var input = file.OpenReadStream())
                {
                    await input.ReadExactlyAsync(bytes, ct);
                }

                var mediaType = isImage ? "Image" : "Video";

                var bucket = isImage
                    ? ImageBucket
                    : VideoBucket;

                var folder = isImage
                    ? ImageFolder
                    : VideoFolder;

                // Compress original JPEG images only.
                if (isImage &&
                    (extension == ".jpg" || extension == ".jpeg"))
                {
                    bytes = await _compression.CompressImageAsync(
                        bytes,
                        extension,
                        90,
                        ct);
                }

                var storedFileName =
                    $"{Guid.NewGuid():N}{extension}";

                var storagePath =
                    $"{folder}/{storedFileName}";

                var mimeType = GetMimeType(extension);

                // -------------------------------------------------
                // 6. UPLOAD ORIGINAL IMAGE / VIDEO
                // -------------------------------------------------

                await _storage.UploadAsync(
                    bucket,
                    storagePath,
                    bytes,
                    mimeType,
                    ct);

                uploadedOriginalBucket = bucket;
                uploadedOriginalPath = storagePath;

                var publicUrl =
                    _storage.GetPublicUrl(bucket, storagePath);

                // -------------------------------------------------
                // 7. UPLOAD VIDEO THUMBNAIL
                // -------------------------------------------------

                if (isVideo)
                {
                    await _storage.UploadAsync(
                        ThumbnailBucket,
                        thumbnailPath!,
                        thumbnailBytes!,
                        thumbnailMimeType!,
                        ct);

                    uploadedThumbnailBucket = ThumbnailBucket;
                    uploadedThumbnailPath = thumbnailPath;

                    thumbnailPublicUrl =
                        _storage.GetPublicUrl(
                            ThumbnailBucket,
                            thumbnailPath!);
                }

                // -------------------------------------------------
                // 8. INSERT DATABASE RECORD
                // -------------------------------------------------

                using var connection = _db.Open();

                var insertSql = @"
                    INSERT INTO public.topbanner
                    (
                        ""bannerMediaName"",
                        ""bannerMediaType"",
                        ""bannerMediaCategory"",
                        ""bannerBucketName"",
                        ""bannerFileName"",
                        ""bannerFilePath"",
                        ""bannerFileUrl"",
                        ""bannerFileExtension"",
                        ""bannerMimeType"",
                        ""bannerFileSize"",

                        ""bannerThumbnailMediaName"",
                        ""bannerThumbnailMediaType"",
                        ""bannerThumbnailBucketName"",
                        ""bannerThumbnailFileName"",
                        ""bannerThumbnailFilePath"",
                        ""bannerThumbnailFileUrl"",
                        ""bannerThumbnailFileExtension"",
                        ""bannerThumbnailMimeType"",

                        ""bannerDeepLinkType"",
                        ""bannerDeepLinkUrl"",
                        ""bannerDisplayOrder"",
                        ""bannerStartDate"",
                        ""bannerEndDate"",
                        ""bannerStatus"",
                        ""bannerCreatedBy"",
                        ""bannerCreatedOn""
                    )
                    VALUES
                    (
                        @Name,
                        @Type,
                        @Category,
                        @Bucket,
                        @FileName,
                        @FilePath,
                        @FileUrl,
                        @Extension,
                        @MimeType,
                        @FileSize,

                        @ThumbnailMediaName,
                        @ThumbnailMediaType,
                        @ThumbnailBucket,
                        @ThumbnailFileName,
                        @ThumbnailFilePath,
                        @ThumbnailFileUrl,
                        @ThumbnailFileExtension,
                        @ThumbnailMimeType,

                        @DeepLinkType,
                        @DeepLinkUrl,

                        COALESCE(
                            (
                                SELECT MAX(""bannerDisplayOrder"") + 1
                                FROM public.topbanner
                                WHERE ""bannerStatus"" = TRUE
                            ),
                            0
                        ),

                        @StartDate,
                        @EndDate,
                        TRUE,
                        @CreatedBy,
                        NOW()
                    )
                    RETURNING ""bannerMediaId"";";

                var parameters = new
                {
                    Name = bannerMediaName.Trim(),
                    Type = mediaType,
                    Category = bannerMediaCategory,

                    Bucket = bucket,
                    FileName = Path.GetFileName(file.FileName),
                    FilePath = storagePath,
                    FileUrl = publicUrl,
                    Extension = extension,
                    MimeType = mimeType,
                    FileSize = (long)bytes.Length,

                    // All eight are NULL for image uploads.
                    ThumbnailMediaName =
                        isVideo ? thumbnailMediaName : null,

                    ThumbnailMediaType =
                        isVideo ? "image" : null,

                    ThumbnailBucket =
                        isVideo ? ThumbnailBucket : null,

                    ThumbnailFileName =
                        isVideo ? thumbnailFileName : null,

                    ThumbnailFilePath =
                        isVideo ? thumbnailPath : null,

                    ThumbnailFileUrl =
                        isVideo ? thumbnailPublicUrl : null,

                    ThumbnailFileExtension =
                        isVideo ? thumbnailExtension : null,

                    ThumbnailMimeType =
                        isVideo ? thumbnailMimeType : null,

                    DeepLinkType = deepLinkType,
                    DeepLinkUrl = bannerDeepLinkUrl,

                    StartDate = bannerStartDate,
                    EndDate = bannerEndDate,

                    CreatedBy = CurrentUser
                };

                var newId =
                    await connection.ExecuteScalarAsync<string>(
                        new CommandDefinition(
                            insertSql,
                            parameters,
                            cancellationToken: ct));

                // -------------------------------------------------
                // 9. GET CREATED RECORD
                // -------------------------------------------------

                var created =
                    await connection.QueryFirstOrDefaultAsync<TopBanner>(
                        new CommandDefinition(
                            SelectSql +
                            @" WHERE ""bannerMediaId"" = @Id",
                            new { Id = newId },
                            cancellationToken: ct));

                // Upload and database insertion succeeded.
                // Prevent cleanup from deleting valid objects.
                uploadedOriginalBucket = null;
                uploadedOriginalPath = null;

                uploadedThumbnailBucket = null;
                uploadedThumbnailPath = null;

                return CreatedAtAction(
                    nameof(GetById),
                    new { id = newId },
                    new
                    {
                        message = "Banner uploaded successfully.",
                        data = created
                    });
            }
            catch (Exception ex)
            {
                // -------------------------------------------------
                // 10. CLEANUP STORAGE IF ANY STEP FAILED
                // -------------------------------------------------

                if (uploadedThumbnailBucket != null &&
                    uploadedThumbnailPath != null)
                {
                    try
                    {
                        await _storage.DeleteAsync(
                            uploadedThumbnailBucket,
                            uploadedThumbnailPath,
                            ct);
                    }
                    catch
                    {
                        // Preserve original exception.
                    }
                }

                if (uploadedOriginalBucket != null &&
                    uploadedOriginalPath != null)
                {
                    try
                    {
                        await _storage.DeleteAsync(
                            uploadedOriginalBucket,
                            uploadedOriginalPath,
                            ct);
                    }
                    catch
                    {
                        // Preserve original exception.
                    }
                }

                return StatusCode(500, new
                {
                    message = "Banner upload failed.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // PUT: api/topbanner/{id}
        // UPDATE BANNER INFORMATION
        // =====================================================

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            string id,
            [FromBody] UpdateTopBannerRequest request,
            CancellationToken ct)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    request.BannerMediaName))
                {
                    return BadRequest(new
                    {
                        message = "Banner name is required."
                    });
                }

                if (request.BannerMediaName.Length > 250)
                {
                    return BadRequest(new
                    {
                        message = "Banner name cannot exceed 250 characters."
                    });
                }

                if (request.BannerStartDate.HasValue &&
                    request.BannerEndDate.HasValue &&
                    request.BannerEndDate < request.BannerStartDate)
                {
                    return BadRequest(new
                    {
                        message = "End date cannot be earlier than start date."
                    });
                }

                var deepLinkType =
                    string.IsNullOrWhiteSpace(
                        request.BannerDeepLinkType)
                    ? "None"
                    : request.BannerDeepLinkType.Trim();

                if (!new[] { "None", "Internal", "External" }
                    .Contains(
                        deepLinkType,
                        StringComparer.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Invalid deep-link type."
                    });
                }

                var deepLinkUrl =
                    deepLinkType.Equals(
                        "None",
                        StringComparison.OrdinalIgnoreCase)
                    ? null
                    : request.BannerDeepLinkUrl;

                using var connection = _db.Open();

                var affected = await connection.ExecuteAsync(
                    new CommandDefinition(
                        @"
                        UPDATE public.topbanner
                        SET
                            ""bannerMediaName"" = @Name,
                            ""bannerMediaCategory"" = @Category,
                            ""bannerDeepLinkType"" = @DeepLinkType,
                            ""bannerDeepLinkUrl"" = @DeepLinkUrl,
                            ""bannerStartDate"" = @StartDate,
                            ""bannerEndDate"" = @EndDate,
                            ""bannerUpdatedBy"" = @UpdatedBy,
                            ""bannerUpdatedOn"" = NOW()
                        WHERE ""bannerMediaId"" = @Id",
                        new
                        {
                            Id = id,
                            Name = request.BannerMediaName.Trim(),
                            Category = request.BannerMediaCategory,
                            DeepLinkType = deepLinkType,
                            DeepLinkUrl = deepLinkUrl,
                            StartDate = request.BannerStartDate,
                            EndDate = request.BannerEndDate,
                            UpdatedBy = CurrentUser
                        },
                        cancellationToken: ct));

                if (affected == 0)
                {
                    return NotFound(new
                    {
                        message = "Banner not found."
                    });
                }

                return Ok(new
                {
                    message = "Banner updated successfully."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to update banner.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // DELETE: api/topbanner/{id}
        // DELETE ORIGINAL MEDIA + THUMBNAIL + DATABASE RECORD
        // =====================================================

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var banner =
                    await connection.QueryFirstOrDefaultAsync<TopBanner>(
                        new CommandDefinition(
                            SelectSql +
                            @" WHERE ""bannerMediaId"" = @Id",
                            new { Id = id },
                            cancellationToken: ct));

                if (banner == null)
                {
                    return NotFound(new
                    {
                        message = "Banner not found."
                    });
                }

                // Delete original image/video.
                await _storage.DeleteAsync(
                    banner.BannerBucketName,
                    banner.BannerFilePath,
                    ct);

                // Delete thumbnail if this is a video banner.
                if (!string.IsNullOrWhiteSpace(
                    banner.BannerThumbnailFilePath) &&
                    !string.IsNullOrWhiteSpace(
                    banner.BannerThumbnailBucketName))
                {
                    await _storage.DeleteAsync(
                        banner.BannerThumbnailBucketName,
                        banner.BannerThumbnailFilePath,
                        ct);
                }

                await connection.ExecuteAsync(
                    new CommandDefinition(
                        @"
                        DELETE FROM public.topbanner
                        WHERE ""bannerMediaId"" = @Id",
                        new { Id = id },
                        cancellationToken: ct));

                return Ok(new
                {
                    message = "Banner deleted successfully."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to delete banner.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // PATCH: api/topbanner/{id}/status
        // UPDATE ACTIVE / INACTIVE STATUS
        // =====================================================

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(
            string id,
            [FromBody] UpdateBannerStatusRequest request,
            CancellationToken ct)
        {
            try
            {
                using var connection = _db.Open();

                var affected = await connection.ExecuteAsync(
                    new CommandDefinition(
                        @"
                        UPDATE public.topbanner
                        SET
                            ""bannerStatus"" = @Status,
                            ""bannerUpdatedBy"" = @UpdatedBy,
                            ""bannerUpdatedOn"" = NOW()
                        WHERE ""bannerMediaId"" = @Id",
                        new
                        {
                            Id = id,
                            Status = request.BannerStatus,
                            UpdatedBy = CurrentUser
                        },
                        cancellationToken: ct));

                if (affected == 0)
                {
                    return NotFound(new
                    {
                        message = "Banner not found."
                    });
                }

                return Ok(new
                {
                    message = request.BannerStatus
                        ? "Banner activated successfully."
                        : "Banner deactivated successfully."
                });
            }
            catch (PostgresException ex)
                when (ex.SqlState == "23505")
            {
                return Conflict(new
                {
                    message = "Another active banner already uses this display order. Change its order before activating this banner."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to update banner status.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // PUT: api/topbanner/order
        // UPDATE DISPLAY ORDER
        // =====================================================

        [HttpPut("order")]
        public async Task<IActionResult> UpdateOrder(
    [FromBody] UpdateBannerOrderRequest request,
    CancellationToken ct)
        {
            if (request?.Items == null || request.Items.Count == 0)
            {
                return BadRequest(new
                {
                    message = "At least one banner is required."
                });
            }

            try
            {
                using var connection = _db.Open();
                using var transaction = connection.BeginTransaction();

                const string sql = @"
            UPDATE public.topbanner
            SET ""bannerDisplayOrder"" = @DisplayOrder
            WHERE ""bannerMediaId""::text = @BannerMediaId";

                foreach (var item in request.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.BannerMediaId))
                    {
                        transaction.Rollback();

                        return BadRequest(new
                        {
                            message = "BannerMediaId is required."
                        });
                    }

                    await connection.ExecuteAsync(
                        sql,
                        new
                        {
                            BannerMediaId = item.BannerMediaId.Trim(),
                            DisplayOrder = item.DisplayOrder
                        },
                        transaction);
                }

                transaction.Commit();

                return Ok(new
                {
                    message = "Banner display order updated successfully."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Unable to update banner display order.",
                    error = ex.Message
                });
            }
        }

        // =====================================================
        // MIME TYPE HELPER
        // =====================================================

        private static string GetMimeType(string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",

                ".mp4" => "video/mp4",
                ".mov" => "video/quicktime",
                ".webm" => "video/webm",

                _ => "application/octet-stream"
            };
        }
    }
}
