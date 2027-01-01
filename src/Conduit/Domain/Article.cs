using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text.Json.Serialization;

namespace Conduit.Domain;

public class Article
{
    [JsonIgnore]
    public int ArticleId { get; init; }

    public string? Slug { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    // omitted (nulled out) in list responses per the RealWorld spec
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Body { get; set; }

    // only the author can see a draft; omitted from published articles to keep the spec's shape
    [JsonPropertyName("draft")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsDraft { get; set; }

    // bookmarks are private: only whether the current user has one is sent, and only when true
    [NotMapped]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Bookmarked { get; set; }

    [JsonIgnore]
    public List<ArticleBookmark> ArticleBookmarks { get; init; } = new();

    public Person? Author { get; init; }

    // served by the comments endpoint, not part of the article in the RealWorld spec
    [JsonIgnore]
    public List<Comment> Comments { get; init; } = new();

    [NotMapped]
    public bool Favorited { get; set; }

    [NotMapped]
    public int FavoritesCount => ArticleFavorites?.Count ?? 0;

    [NotMapped]
    public List<string> TagList =>
        [.. ArticleTags.Where(x => x.TagId is not null).Select(x => x.TagId!)];

    [JsonIgnore]
    public List<ArticleTag> ArticleTags { get; init; } = new();

    [JsonIgnore]
    public List<ArticleFavorite> ArticleFavorites { get; init; } = new();

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; set; }

    // when the article was first published; null while it has never been published
    [JsonIgnore]
    public DateTime? PublishedAt { get; set; }

    // only sent when it differs from createdAt (published from a draft), to keep the spec's shape
    [NotMapped]
    [JsonPropertyName("publishedAt")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? DelayedPublishedAt => PublishedAt == CreatedAt ? null : PublishedAt;
}
