namespace ASPCoreFirstApp.ViewModels;

public sealed record RentalHistoryItemVm(int Id, string MovieName, DateTime RentedAt);

public sealed record MovieRentalCountVm(int MovieId, string MovieName, int RentalCount);
