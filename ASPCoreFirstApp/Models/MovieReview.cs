using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ASPCoreFirstApp.Models;

[BsonIgnoreExtraElements]
public class MovieReview
{
    [BsonId]
    public ObjectId Id { get; set; }

    [BsonElement("movieId")]
    public int MovieId { get; set; }

    [BsonElement("rating")]
    [BsonIgnoreIfNull]
    public int? Rating { get; set; }

    [BsonElement("comment")]
    [BsonIgnoreIfNull]
    public string? Comment { get; set; }

    [BsonElement("tags")]
    [BsonIgnoreIfNull]
    public string[]? Tags { get; set; }

    [BsonElement("spoiler")]
    [BsonIgnoreIfNull]
    public bool? IsSpoiler { get; set; }

    [BsonElement("language")]
    [BsonIgnoreIfNull]
    public string? Language { get; set; }
}
