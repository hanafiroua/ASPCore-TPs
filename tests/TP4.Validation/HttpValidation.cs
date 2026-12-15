using System.Net;
using System.Text.RegularExpressions;
using ASPCoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

internal static class HttpValidation
{
    public const string ClientEmail = "cliente.tp4@example.test";
    public const string OtherEmail = "autre.tp4@example.test";
    private const string AdminEmail = "admin.tp4@example.test";

    public static async Task RunAsync(ValidationDatabases databases, string output)
    {
        var adminPassword = NewPassword();
        var clientPassword = NewPassword();
        await using var app = await ValidationApp.StartAsync(databases, AdminEmail, adminPassword);
        using var anonymous = new BrowserSession(app.BaseAddress);
        using var client = new BrowserSession(app.BaseAddress);
        using var admin = new BrowserSession(app.BaseAddress);
        await using var identity = databases.Identity();
        await using var rentalDb = databases.Rental();
        await using var catalogDb = databases.Catalog();

        var catalog = await anonymous.GetAsync("/Movie");
        var hasTitle = catalog.Body.Contains("Inception");
        var hasRentalsLink = catalog.Body.Contains("Mes locations");
        ValidationTrace.Scenario(output, 1, "Catalogue anonyme", "Liste affichée sans le lien Mes locations.",
            $"GET /Movie → {catalog.Code} ; Inception = {hasTitle} ; lien Mes locations = {hasRentalsLink}.",
            catalog.Code == 200 && hasTitle && !hasRentalsLink);

        var challenge = await anonymous.GetAsync("/Rental/MesLocations");
        var loginPage = await anonymous.GetAsync(challenge.LocationOr("/Identity/Account/Login"));
        ValidationTrace.Scenario(output, 2, "Mes locations en anonyme", "Redirection vers la connexion.",
            $"GET /Rental/MesLocations → {challenge.Result} ; page de connexion → {loginPage.Code}.",
            challenge.RedirectsTo("/Identity/Account/Login") && challenge.Location.Contains("ReturnUrl=") && loginPage.Code == 200);

        var registration = await client.RegisterAsync(ClientEmail, "Tunis", clientPassword);
        var user = await identity.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Email == ClientEmail);
        var customer = user?.CustomerId is int customerId
            ? await rentalDb.Customers.AsNoTracking().SingleOrDefaultAsync(row => row.Id == customerId) : null;
        var role = user is null ? null : await identity.UserRoles.Where(link => link.UserId == user.Id)
            .Join(identity.Roles, link => link.RoleId, row => row.Id, (link, row) => row.Name).SingleOrDefaultAsync();
        ValidationTrace.Scenario(output, 3, "Inscription avec une ville", "Compte Identity et profil Customer créés.",
            $"POST Register → {registration.Result} ; City = {user?.City} ; CustomerId = {customer?.Id} ; rôle = {role}.",
            registration.Code == 302 && user?.City == "Tunis" && customer is not null &&
            user.Id == customer.IdentityUserId && customer.Email == ClientEmail && role == AppRoles.Customer);

        const int movieId = 1;
        var film = await client.GetAsync($"/Movie/Details/{movieId}");
        var token = BrowserSession.Token(film.Body);
        var rentalPost = await client.PostAsync($"/Rental/Louer/{movieId}", token);
        var myRentals = await client.GetAsync(rentalPost.LocationOr("/Rental/MesLocations"));
        var written = await rentalDb.Rentals.AsNoTracking().SingleOrDefaultAsync(row => row.MovieId == movieId);
        var available = await catalogDb.Movies.Where(movie => movie.Id == movieId).Select(movie => movie.IsAvailable).SingleAsync();
        var confirmation = myRentals.Body.Contains("Location enregistrée.");
        ValidationTrace.Scenario(output, 4, "Louer Inception", "Une location est créée et le film devient indisponible.",
            $"POST /Rental/Louer/1 → {rentalPost.Result} ; historique → {myRentals.Code} ; " +
            $"confirmation = {confirmation} ; IsAvailable = {available} ; location = {written?.Id}.",
            film.Code == 200 && film.Body.Contains("/Rental/Louer/1") && rentalPost.RedirectsTo("/Rental/MesLocations") &&
            myRentals.Code == 200 && myRentals.Body.Contains("Inception") && confirmation && !available &&
            written is not null && written.CustomerId == customer?.Id);

        var retry = await client.PostAsync($"/Rental/Louer/{movieId}", token);
        var refusal = await client.GetAsync(retry.LocationOr("/Rental/MesLocations"));
        var rentalCount = await rentalDb.Rentals.CountAsync(row => row.MovieId == movieId);
        var refused = refusal.Body.Contains("Ce film n’est plus disponible.");
        ValidationTrace.Scenario(output, 5, "Relouer Inception", "Message métier, une seule location en base.",
            $"Second POST → {retry.Result} ; historique → {refusal.Code} ; message de refus = {refused} ; COUNT = {rentalCount}.",
            retry.RedirectsTo("/Rental/MesLocations") && refusal.Code == 200 && refused && rentalCount == 1);

        var forbidden = await client.GetAsync("/Genre/Create");
        var denied = await client.GetAsync(forbidden.LocationOr("/Identity/Account/AccessDenied"));
        ValidationTrace.Scenario(output, 6, "Client sur la création d’un genre", "Accès refusé.",
            $"GET /Genre/Create → {forbidden.Result} ; page Accès refusé → {denied.Code}.",
            forbidden.RedirectsTo("/Identity/Account/AccessDenied") && denied.Code == 403 && denied.Body.Contains("Accès refusé"));

        var adminLogin = await admin.LoginAsync(AdminEmail, adminPassword);
        var create = await admin.GetAsync("/Genre/Create");
        var created = await admin.PostAsync("/Genre/Create", BrowserSession.Token(create.Body), ("Name", "TP4 Genre HTTP"));
        var createdGenre = await catalogDb.Genres.AsNoTracking().SingleOrDefaultAsync(row => row.Name == "TP4 Genre HTTP");
        var genreIndex = await admin.GetAsync(created.LocationOr("/Genre"));
        ValidationTrace.Scenario(output, 7, "Admin crée un genre", "Le genre est ajouté et affiché.",
            $"Connexion admin → {adminLogin.Code} ; GET création → {create.Code} ; POST création → {created.Result} ; " +
            $"liste → {genreIndex.Code} ; genre TP4 Genre HTTP présent en base = {createdGenre is not null}.",
            adminLogin.Code == 302 && create.Code == 200 && created.Code == 302 && createdGenre is not null &&
            genreIndex.Code == 200 && genreIndex.Body.Contains(createdGenre.Name));

        var userList = await admin.GetAsync("/UserManagement");
        var showsCity = userList.Body.Contains("<td>Tunis</td>");
        ValidationTrace.Scenario(output, 8, "Admin ouvre les utilisateurs", "E-mails et villes affichés.",
            $"GET /UserManagement → {userList.Code} ; adresse client = {userList.Body.Contains(ClientEmail)} ; Tunis = {showsCity}.",
            userList.Code == 200 && userList.Body.Contains(ClientEmail) && userList.Body.Contains(AdminEmail) && showsCity);

        using var diagnostics = new StreamWriter(Path.Combine(output, "12-autorisation-et-regressions.txt"));
        var details = await anonymous.GetAsync("/Movie/Details/1");
        var clientHistory = await client.GetAsync("/Rental/MesLocations");
        var adminHistory = await admin.GetAsync("/Rental/MesLocations");
        var anonymousRental = await anonymous.PostAsync("/Rental/Louer/1", "");
        var missingToken = await client.PostAsync("/Rental/Louer/1", "");
        Check(details.Code == 200 && details.Body.Contains("Indisponible") &&
            clientHistory.Code == 200 && adminHistory.Code == 200 &&
            anonymousRental.RedirectsTo("/Identity/Account/Login") && missingToken.Code == 400,
            $"Détails anonymes {details.Code}, historiques client/admin {clientHistory.Code}/{adminHistory.Code}, " +
            $"POST anonyme {anonymousRental.Result}, POST sans jeton {missingToken.Code}.");

        foreach (var path in new[] { "/Movie/Create", "/Movie/Edit/2", "/Movie/Delete/2", "/Genre/Create",
            $"/Genre/Edit/{createdGenre!.Id}", $"/Genre/Delete/{createdGenre.Id}", "/UserManagement" })
        {
            var withoutAccount = await anonymous.GetAsync(path);
            var withoutRole = await client.GetAsync(path);
            var withRole = await admin.GetAsync(path);
            Check(withoutAccount.RedirectsTo("/Identity/Account/Login") &&
                withoutRole.RedirectsTo("/Identity/Account/AccessDenied") && withRole.Code == 200,
                $"GET {path} | anonyme {withoutAccount.Result} | client {withoutRole.Result} | Admin {withRole.Code}.");
        }

        var clientToken = BrowserSession.Token(clientHistory.Body);
        var createFilmDenied = await client.PostAsync("/Movie/Create", clientToken,
            ("Name", "TP4 Film interdit"), ("GenreId", createdGenre!.Id.ToString()));
        var createFilm = await admin.PostAsync("/Movie/Create", BrowserSession.Token((await admin.GetAsync("/Movie/Create")).Body),
            ("Name", "TP4 Film HTTP"), ("GenreId", createdGenre.Id.ToString()));
        var testFilm = await catalogDb.Movies.AsNoTracking().SingleOrDefaultAsync(row => row.Name == "TP4 Film HTTP");
        Check(createFilmDenied.RedirectsTo("/Identity/Account/AccessDenied") && createFilm.Code == 302 &&
            testFilm is { IsAvailable: true } && !await catalogDb.Movies.AnyAsync(row => row.Name == "TP4 Film interdit"),
            $"POST création film | client {createFilmDenied.Result} | Admin {createFilm.Result} ; film disponible = {testFilm?.IsAvailable}.");

        var movieEditPath = $"/Movie/Edit/{testFilm!.Id}";
        var editFilm = await admin.PostAsync(movieEditPath, BrowserSession.Token((await admin.GetAsync(movieEditPath)).Body),
            ("Name", "TP4 Film modifié"), ("GenreId", createdGenre.Id.ToString()));
        var edited = await catalogDb.Movies.AnyAsync(row => row.Id == testFilm.Id && row.Name == "TP4 Film modifié");
        var movieDeletePath = $"/Movie/Delete/{testFilm.Id}";
        var deleteFilm = await admin.PostAsync(movieDeletePath, BrowserSession.Token((await admin.GetAsync(movieDeletePath)).Body));
        Check(editFilm.Code == 302 && edited && deleteFilm.Code == 302 && !await catalogDb.Movies.AnyAsync(row => row.Id == testFilm.Id),
            $"Film modifié {editFilm.Code}, vérifié en base = {edited} ; suppression {deleteFilm.Code}.");

        var genreEditPath = $"/Genre/Edit/{createdGenre.Id}";
        var updateGenre = await admin.PostAsync(genreEditPath, BrowserSession.Token((await admin.GetAsync(genreEditPath)).Body),
            ("Name", "TP4 Genre modifié"));
        var changedGenre = await catalogDb.Genres.AnyAsync(row => row.Id == createdGenre.Id && row.Name == "TP4 Genre modifié");
        var genreDeletePath = $"/Genre/Delete/{createdGenre.Id}";
        var deleteGenre = await admin.PostAsync(genreDeletePath, BrowserSession.Token((await admin.GetAsync(genreDeletePath)).Body));
        var protectedGenre = await admin.GetAsync($"/Genre/Delete/{await catalogDb.Movies.Where(movie => movie.Id == 1).Select(movie => movie.GenreId).SingleAsync()}");
        Check(updateGenre.Code == 302 && changedGenre && deleteGenre.Code == 302 && protectedGenre.Code == 409 &&
            !await catalogDb.Genres.AnyAsync(row => row.Id == createdGenre.Id),
            $"Modification genre {updateGenre.Code} ; suppression genre vide {deleteGenre.Code} ; genre avec films {protectedGenre.Code}.");

        using var other = new BrowserSession(app.BaseAddress);
        var otherRegistration = await other.RegisterAsync(OtherEmail, "Sfax", NewPassword());
        var otherHistory = await other.GetAsync("/Rental/MesLocations");
        var rentalDetailsPath = $"/Rental/Details/{written!.Id}";
        var ownerDetail = await client.GetAsync(rentalDetailsPath);
        var otherDetail = await other.GetAsync(rentalDetailsPath);
        var missingDetail = await other.GetAsync($"/Rental/Details/{int.MaxValue}");
        Check(otherRegistration.Code == 302 && otherHistory.Code == 200 && otherHistory.Body.Contains("Aucune location") &&
            !otherHistory.Body.Contains("Inception") && ownerDetail.Code == 200 && ownerDetail.Body.Contains("Inception") &&
            otherDetail.Code == 404 && missingDetail.Code == 404,
            $"Q11 | propriétaire {ownerDetail.Code}, autre client {otherDetail.Code}, détail inexistant {missingDetail.Code}, historique autre client vide.");

        var review = await anonymous.PostAsync("/Movie/Reviews/1", BrowserSession.Token(details.Body),
            ("Input.Rating", "4"), ("Input.Comment", "Avis de validation TP4"), ("Input.Tags", "tp4, cinéma"),
            ("Input.IsSpoiler", "true"), ("Input.Language", "fr"));
        var updatedDetails = await anonymous.GetAsync("/Movie/Details/1");
        var released = await anonymous.GetAsync("/Movie/released/2026/12");
        var customerProjection = await admin.GetAsync("/Customer?mode=projection");
        var originalCustomer = await admin.GetAsync("/MovieCustomer/CustomerDetails/1");
        Check(review.RedirectsTo("/Movie/Details/1") && updatedDetails.Body.Contains("Avis de validation TP4") &&
            updatedDetails.Body.Contains("tp4, cinéma") && updatedDetails.Body.Contains("4 / 5") &&
            released.Code == 200 && released.Body.Contains("Mois : 12") && customerProjection.Code == 200 &&
            originalCustomer.Code == 200 && originalCustomer.Body.Contains("Ahmed"),
            $"TP1 route de sortie {released.Code} ; TP2 projection clients {customerProjection.Code} ; " +
            $"TP3 POST avis {review.Result}, note, commentaire et tags relus via MongoDB.");

        var logout = await other.PostAsync("/Identity/Account/Logout", BrowserSession.Token(otherHistory.Body));
        var afterLogout = await other.GetAsync("/Rental/MesLocations");
        Check(logout.Code == 302 && afterLogout.RedirectsTo("/Identity/Account/Login"),
            $"POST Logout {logout.Result} ; Mes locations après déconnexion {afterLogout.Result}.");

        const string rejectedEmail = "politique.tp4@example.test";
        var weakPassword = await anonymous.RegisterAsync(rejectedEmail, "Sfax", new string('a', 9));
        var rejected = !await identity.Users.AnyAsync(row => row.Email == rejectedEmail);
        Check(weakPassword.Code == 200 && rejected,
            $"Politique de mot de passe | chaîne de neuf minuscules : formulaire {weakPassword.Code}, compte absent = {rejected}.");

        var invertedAssembly = Environment.GetEnvironmentVariable("TP4_INVERTED_APP");
        if (!string.IsNullOrEmpty(invertedAssembly))
        {
            await using var inverted = await ValidationApp.StartAsync(databases, AdminEmail, adminPassword, invertedAssembly);
            using var reversedBrowser = new BrowserSession(inverted.BaseAddress);
            var signIn = await reversedBrowser.LoginAsync(ClientEmail, clientPassword);
            var publicPage = await reversedBrowser.GetAsync("/Movie");
            var restrictedPage = await reversedBrowser.GetAsync("/Rental/MesLocations");
            Check(signIn.Code == 302 && publicPage.Code == 200 && publicPage.Body.Contains("Mes locations") &&
                restrictedPage.RedirectsTo("/Identity/Account/Login"),
                $"Q7 | ordre inversé : Login {signIn.Code}, catalogue avec menu connecté {publicPage.Code}, " +
                $"Mes locations {restrictedPage.Result} ; ordre normal : Mes locations avec le même compte {clientHistory.Code}.");
        }
        else
        {
            diagnostics.WriteLine("Q7 | Exécution avec ordre inversé non demandée dans cette invocation.");
        }

        return;

        void Check(bool success, string details)
        {
            diagnostics.WriteLine(details);
            ValidationTrace.Require(success, details);
        }
    }

    internal static string NewPassword() => $"Aa0!{Guid.NewGuid():N}";

    private sealed class BrowserSession(Uri baseAddress) : IDisposable
    {
        private readonly HttpClient _client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(15)
        };

        public async Task<Response> GetAsync(string path) => await ReadAsync(await _client.GetAsync(path));

        public async Task<Response> PostAsync(string path, string token, params (string Key, string Value)[] fields)
        {
            var entries = fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)).ToList();
            if (token.Length > 0)
            {
                entries.Add(new("__RequestVerificationToken", token));
            }

            return await ReadAsync(await _client.PostAsync(path, new FormUrlEncodedContent(entries)));
        }

        public async Task<Response> RegisterAsync(string email, string city, string password)
        {
            const string path = "/Identity/Account/Register";
            return await PostAsync(path, Token((await GetAsync(path)).Body), ("Input.Email", email),
                ("Input.City", city), ("Input.Password", password), ("Input.ConfirmPassword", password));
        }

        public async Task<Response> LoginAsync(string email, string password)
        {
            const string path = "/Identity/Account/Login";
            return await PostAsync(path, Token((await GetAsync(path)).Body), ("Input.Email", email), ("Input.Password", password));
        }

        public static string Token(string body)
        {
            var match = Regex.Match(body, "name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"");
            return match.Success ? match.Groups[1].Value : throw new InvalidOperationException("Jeton antiforgery absent.");
        }

        public void Dispose() => _client.Dispose();

        private static async Task<Response> ReadAsync(HttpResponseMessage response)
        {
            using (response)
            {
                var uri = response.Headers.Location;
                var location = uri is null ? "" : uri.IsAbsoluteUri ? uri.PathAndQuery : uri.OriginalString;
                return new Response((int)response.StatusCode, location, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
            }
        }
    }

    private sealed record Response(int Code, string Location, string Body)
    {
        public string Result => Location.Length == 0 ? Code.ToString() : $"{Code} {Location}";
        public string LocationOr(string fallback) => Location.Length == 0 ? fallback : Location;
        public bool RedirectsTo(string path) => Code == 302 && Location.Split('?')[0] == path;
    }
}
