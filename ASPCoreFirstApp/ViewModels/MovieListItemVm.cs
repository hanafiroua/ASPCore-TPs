namespace ASPCoreFirstApp.ViewModels;

public sealed record MovieListItemVm(string Name, string GenreName, bool IsAvailable);

public sealed record GenreMovieCountVm(Guid GenreId, string GenreName, int MovieCount);
