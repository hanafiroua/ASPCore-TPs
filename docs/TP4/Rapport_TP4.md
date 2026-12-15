# TP4 — Architecture en couches, Repository générique et Identity

| Informations | Remise |
| --- | --- |
| Module | Frameworks de développement |
| Nom et prénom | Roua Hanafi |
| Année universitaire | 2026/2027 |
| Projet | ASPCoreFirstApp |
| Dépôt GitHub | [hanafiroua/ASPCore-TPs](https://github.com/hanafiroua/ASPCore-TPs/tree/TP4) |
| Branche | TP4 |

## Sommaire

| Page | Section |
| --- | --- |
| 2 | 1. Introduction et objectifs |
| 2 | 2. Architecture de la solution |
| 2–4 | 3. Réponses aux questions Q1 à Q11 |
| 5 | 4. Requêtes LINQ et analyse SQL |
| 6 | 5. Configuration Identity |
| 7 | 6. Validation des huit scénarios |
| 8 | 7. Ce qui n'a pas marché et comment je l'ai résolu |
| 8 | 8. Conclusion |

<!-- pagebreak -->

## 1. Introduction et objectifs

Le TP4 poursuit le projet MVC des TP1 à TP3. L’objectif est de déplacer l’accès aux données derrière des repositories, de composer les requêtes LINQ dans les services et de sécuriser le parcours de location avec ASP.NET Core Identity. Un visiteur consulte le catalogue, un client connecté loue un film et l’administrateur gère les films et les genres.

## 2. Architecture de la solution

```text
Controller MVC → Service → Repository EF Core → DbContext → SQL Server
                      └─→ Repository d’avis → Collection MongoDB

ASPCoreFirstApp/
  Controllers/    Services/        Repositories/
  Models/         ViewModels/      Views/
  Data/           Migrations/      Areas/Identity/Pages/
tests/TP4.Validation/
docs/TP4/captures/
```

Les contrôleurs traitent le routage, la validation MVC et les réponses HTTP. Les services portent les filtres composés, les projections et les règles de location. Les repositories fournissent les ensembles EF Core et les opérations MongoDB. Identity utilise `UserManager<ApplicationUser>` et ses stores EF Core.

| Contexte ou stockage | Responsabilité |
| --- | --- |
| ApplicationDbContext (catalogue), CinemaDb | Films, genres, disponibilités et RowVersion |
| RentalDbContext, CinemaRentalDb | Clients, abonnements et locations |
| AppIdentityDbContext, CinemaIdentityDb | Comptes, rôles, ville et référence du client |
| MongoDB, CinemaReviews | Documents d’avis, notes et champs facultatifs |

## 3. Réponses aux questions Q1 à Q11

### Q1. Résolution du repository

> Lancez l'application. Vous obtenez probablement une InvalidOperationException à la résolution du repository. Expliquez précisément pourquoi, en tenant compte du fait que votre solution possède deux DbContext. Proposez une solution et justifiez-la par rapport à au moins une alternative (paramètre de type supplémentaire TContext, ou repositories spécifiques par contexte).

`AddDbContext<T>()` enregistre chaque type concret. Une injection du type de base `DbContext` échoue dans le conteneur testé, qui ne possède aucune inscription pour ce type (trace 11). Le générique ouvert reçoit le contexte du catalogue et trois inscriptions fermées dirigent `Customer`, `MembershipType` et `Rental` vers le contexte des locations. Un paramètre `TContext` rendrait le contexte explicite dans le type du repository, avec une configuration DI par paire entité–contexte ou une interface à deux paramètres. Les inscriptions fermées préservent ici `IGenericRepository<T>` et réutilisent l’implémentation du CRUD.

### Q2. Point de sauvegarde

> Où appeler SaveChangesAsync() dans le repository, dans le service, ou dans une classe dédiée (Unit of Work) ?

Le service appelle `SaveChangesAsync()` via le repository lorsque l’opération est complète. `AddAsync`, `Update` et `Remove` préparent les écritures. Une sauvegarde à chaque méthode validerait les changements séparément. Le `DbContext` remplit déjà le rôle d’unité de travail pour chaque base. Les opérations entre bases utilisent une compensation.

<!-- pagebreak -->

### Q3. Repository MongoDB

> IReviewRepository pour les avis MongoDB (TP3). Il ne doit pas hériter d'IGenericRepository<T> : expliquez pourquoi (Q3).

`IReviewRepository` expose l’insertion et la lecture des avis par identifiant de film. Son implémentation utilise `IMongoCollection<MovieReview>`, des documents BSON et le filtre MongoDB. Le repository EF Core suit des entités dans un `DbContext` et valide les écritures groupées. L’insertion d’un avis utilise directement le pilote MongoDB. Une interface propre à chaque stockage rend ces contrats explicites.

### Q4. Historique et deux contextes

> Rental est dans RentalDbContext, Movie dans CatalogDbContext. Pourquoi une requête LINQ join entre les deux ne peut-elle pas être traduite en un seul SQL ? Quelle stratégie en deux requêtes adoptez-vous (et quel risque de performance faut-il éviter : le « N+1 ») ? Réalisez-la.

Un arbre de requête EF Core s’exécute par un seul contexte, avec son modèle et sa connexion. Les racines issues des deux contextes appartiennent à des fournisseurs de requête distincts. Le service lit les locations d’un client, extrait les identifiants de films distincts, puis charge les titres en une fois avec `Contains`. Un dictionnaire relie les résultats et prévoit un libellé si un titre manque. Le test a mesuré deux commandes pour deux locations. Un historique vide a demandé une seule commande (trace 09).

### Q5. Durées de vie

> que se passe-t-il, et pourquoi, si l'on enregistre MovieService en singleton ? Reproduisez l'erreur ou le comportement et expliquez la notion de captive dependency.

`Scoped` crée une instance par portée, généralement la requête HTTP. `Transient` crée une instance à chaque résolution. `Singleton` garde une instance pendant la vie de l’application. Le test du singleton a levé `InvalidOperationException`, avec « Cannot consume scoped service » pour les options du contexte. Cette dépendance captive prolongerait la vie du contexte et partagerait son suivi d’entités entre requêtes. Le service final est Scoped. Le test a retrouvé la même instance dans une portée et des instances distinctes dans deux portées (trace 11).

### Q6. Contexte Identity

> Où placer Identity ? Trois options : dans CatalogDbContext, dans RentalDbContext, ou dans un troisième contexte dédié AppIdentityDbContext. Choisissez et justifiez (Q6) en vous appuyant sur la responsabilité de chaque contexte.

Dans le catalogue, les comptes partageraient les migrations des films. Dans `RentalDbContext`, ils partageraient la base des clients et une FK locale serait envisageable. Le contexte dédié isole les comptes et les migrations Identity. `CustomerId` est une référence applicative car SQL Server n’établit pas de clé étrangère entre ces bases. La table existante `rental.Customers` et sa relation avec les locations ont déterminé l’emplacement du profil créé à l’inscription, malgré la mention « dans le catalogue » à l’étape II.2.

### Q7. Ordre des middlewares

> que se passe-t-il si vous inversez ces deux appels ? Testez et décrivez le comportement observé.

Dans la compilation d’essai, la connexion a renvoyé 302 et le catalogue public a affiché le menu connecté. Sur `/Rental/MesLocations`, l’autorisation a statué avant le chargement de l’identité du cookie et a redirigé le client connecté vers Login. Le même compte a obtenu 200 avec `UseAuthentication()` avant `UseAuthorization()`, l’ordre conservé dans l’application. [Trace 17 de l’essai instrumenté](captures/17-ordre-middlewares-q7.txt).

<!-- pagebreak -->

### Q8. Inscription et compensation

> Les deux écritures (utilisateur, client) sont dans deux bases. Que se passe-t-il si la seconde échoue ? Décrivez deux stratégies (compensation, ou création paresseuse du Customer à la première location) et implémentez celle que vous jugez la plus robuste.

Une création paresseuse rend l’inscription indépendante de la base des locations et crée le profil à la première location. Le TP attend le profil dès l’inscription, ce qui motive la compensation. Identity crée le compte dans une transaction locale, puis le service crée le profil Standard et enregistre le lien et le rôle avant la validation Identity. Après un échec, il vérifie si Identity a validé la transaction avant de supprimer un profil créé pour cet identifiant. Les pannes injectées à l’écriture du client et à l’attribution du rôle ont laissé zéro compte et zéro client pour les deux inscriptions. Si la vérification de l’état échoue aussi, l’identifiant est journalisé pour rapprochement (trace 13).

### Q9. Accès anonyme et rôle insuffisant

> Quelle est la différence de comportement HTTP entre un utilisateur non connecté et un utilisateur connecté sans le bon rôle qui accède à une action [Authorize(Roles = "Admin")] ? Donnez les codes ou redirections observés.

Sur `/Genre/Create`, l’anonyme reçoit 302 vers `/Identity/Account/Login` avec `ReturnUrl`, puis 200 sur le formulaire. Le client connecté reçoit 302 vers `/Identity/Account/AccessDenied`, dont la page renvoie 403. L’administrateur reçoit 200 sur le formulaire. Les écrans protégés des films, des genres et des utilisateurs ont suivi la même règle (trace 12).

### Q10 (concurrence). Deux demandes pour un film

> Deux clients cliquent sur « Louer » pour le même film au même instant. Montrez, par un scénario précis, comment le film peut être loué deux fois. Proposez et implémentez une protection ([ConcurrencyCheck] ou RowVersion sur Movie) et décrivez le comportement attendu quand DbUpdateConcurrencyException est levée.

Si deux requêtes lisent la même disponibilité avant d’écrire, des mises à jour filtrées par le seul identifiant peuvent toutes deux aboutir et chacune peut insérer une location. `[ConcurrencyCheck]` compare une valeur d’origine choisie par l’application. `[Timestamp]` utilise ici une `rowversion` générée par SQL Server lors de chaque écriture. Le service réserve d’abord le film. Le conflit de version donne un message métier à la demande perdante avant toute insertion de location. Si l’écriture de location échoue ensuite, le service vérifie qu’elle n’a pas abouti avant de libérer le film.

Un intercepteur a synchronisé les deux demandes après lecture. Résultat mesuré : une `DbUpdateConcurrencyException`, un succès et une seule location en base. Une panne injectée séparément à l’insertion a laissé zéro location et rendu le film disponible. L’expérience est reproductible avec le projet de validation (trace 13).

### Q11 (sécurité). Propriété d’une location

> Ajoutez une action Details(int id) d'une location. Montrez qu'un client peut lire la location d'un autre client en changeant l'identifiant dans l'URL, puis corrigez la faille (contrôle de propriété côté service). Nommez cette classe de vulnérabilité.

Une IDOR est une référence directe à un objet dont l’accès est insuffisamment contrôlé. Le service filtre par identifiant de location et par client du compte courant.

**Simulation en mémoire.** Les clients fictifs A et B possèdent respectivement les locations 3 et 2.

| Demande du client | Avant · ID seul | Après · ID et propriétaire |
| --- | --- | --- |
| A demande 3 ou B demande 2 | Location demandée | Location demandée |
| A demande 2 ou B demande 3 | Location demandée | Aucun résultat |

**Tests HTTP sur l’application sécurisée.** Pour A, la location 3 (The Matrix) répond `200` ([capture 19](https://github.com/hanafiroua/ASPCore-TPs/blob/TP4/docs/TP4/captures/19-q11-client-a-location-3-http-200.png)) et la 2 répond `404` ([capture 21](https://github.com/hanafiroua/ASPCore-TPs/blob/TP4/docs/TP4/captures/21-q11-client-a-location-2-http-404.png)). Pour B, la location 2 (Inception) répond `200` ([capture 20](https://github.com/hanafiroua/ASPCore-TPs/blob/TP4/docs/TP4/captures/20-q11-client-b-location-2-http-200.png)) et la 3 répond `404` ([capture 22](https://github.com/hanafiroua/ASPCore-TPs/blob/TP4/docs/TP4/captures/22-q11-client-b-location-3-http-404.png)). [Trace automatisée 18](captures/18-q11-controle-propriete.txt).

<!-- pagebreak -->

## 4. Requêtes LINQ et analyse SQL

Toutes les requêtes utilisent la syntaxe méthode. Les exemples proviennent du jeu de données LocalDB de validation (trace 09).

| N° | Requête et objectif | Opérateurs et rôle | Résultat observé |
| --- | --- | --- | --- |
| 1 | Catalogue, genre choisi | `Where` restreint au genre sélectionné | TP4 Aventure affiche Atlas, Boréal et Cité. Genre vide : 0. |
| 2 | Trier par nom, puis genre | `OrderBy` trie les titres, `ThenBy` départage par genre puis ID | Les deux Atlas sont classés Aventure, puis Comédie. |
| 3 | `GetByGenreAsync` | `Where` compare le Guid, `Include` charge le genre | TP4 Comédie retourne un film avec son genre. |
| 4 | Disponibles, par genre et page | `Where`, `OrderBy`, `ThenBy`, `Skip` saute et `Take` limite | Page 2, taille 1 : Boréal. Page 3 : 0. |
| 5 | `GetMovieListAsync` | `Select` produit le DTO titre, genre et disponibilité | 9 DTO, dont Cité indisponible. |
| 6 | `GetMovieCountByGenreAsync` | `GroupBy` et `Count`, jointure gauche, `OrderByDescending` | TP4 Aventure : 3. TP4 Vide : 0. |
| 7 | `SearchAsync` | `IQueryable` et `Where` chaînés selon les filtres, collation insensible à la casse | « aTLaS », Comédie et disponible : Atlas. |
| 8 | `CanDeleteGenreAsync` | `Any` vérifie l’existence, `All` l’absence d’un film du genre | Vide : vrai. Aventure et genre inconnu : faux. |
| 9 | `GetLastRentalsAsync` | `OrderByDescending` trie les dates, `Take` garde n lignes | Client 1, n = 1 : 2 déc. à 10 h UTC. n = 0 : vide. |
| 10 | `GetMostRentedMoviesAsync` | `GroupBy`, `Count`, tri décroissant et `Take` | Cité en tête, avec 2 locations. |
| 11 | `GetNeverRentedMoviesAsync` | `Distinct` liste les films loués, `Contains` inversé les exclut | 8 films, dont Atlas. Cité est exclu. |
| 12 | `GetAverageRentalsPerCustomerAsync` | `Count` par client, jointure gauche pour les zéros, `Average` à la fin | 3 locations pour 5 clients, soit 0,6. |

### SQL de la requête n°4

**Version différée avec pagination SQL**

```sql
DECLARE @genreId_Value uniqueIdentifier = '2b81e412-88ff-47bc-295f-08df5afa5343';
DECLARE @p int = 1;

SELECT [m].[Id], [m].[GenreId], [m].[IsAvailable], [m].[Name], [m].[RowVersion], [g].[Id], [g].[LegacyId], [g].[Name]
FROM [Movies] AS [m]
INNER JOIN [Genres] AS [g] ON [m].[GenreId] = [g].[Id]
WHERE [m].[GenreId] = @genreId_Value AND [m].[IsAvailable] = CAST(1 AS bit)
ORDER BY [m].[Name], [g].[Name], [m].[Id]
OFFSET @p ROWS FETCH NEXT @p ROWS ONLY
```

**Version expérimentale avec ToList() avant la pagination**

```sql
DECLARE @genreId_Value uniqueIdentifier = '2b81e412-88ff-47bc-295f-08df5afa5343';

SELECT [m].[Id], [m].[GenreId], [m].[IsAvailable], [m].[Name], [m].[RowVersion], [g].[Id], [g].[LegacyId], [g].[Name]
FROM [Movies] AS [m]
INNER JOIN [Genres] AS [g] ON [m].[GenreId] = [g].[Id]
WHERE [m].[GenreId] = @genreId_Value AND [m].[IsAvailable] = CAST(1 AS bit)
ORDER BY [m].[Name], [g].[Name], [m].[Id]
```

Le premier `IQueryable` reste différé jusqu’à `ToListAsync()`. SQL Server exécute `OFFSET` pour `Skip(1)` et `FETCH NEXT` pour `Take(1)`. Le second essai matérialise le filtre et le tri dès `ToList()`, puis pagine en mémoire. Les deux renvoient Boréal, avec une ligne transférée pour le premier et deux pour le second. Plus le genre contient de films disponibles, plus la matérialisation précoce accroît le trafic et la mémoire côté application. Le parcours normal pagine sur le serveur.

<!-- pagebreak -->

## 5. Configuration Identity

`ApplicationUser` étend `IdentityUser`. La page Register collecte `City` et ouvre la session après la création du compte et de son profil. Register, Login et Logout ont été générées avec l’outil de scaffolding. La politique exige huit caractères au minimum, dont une majuscule et un chiffre. Le seed crée les rôles `Admin` et `Customer`. L’e-mail et le mot de passe du compte Admin sont lus dans la configuration.

![Capture 15. Les sept tables AspNet créées, relevées dans sys.tables sur la base de validation.](captures/15-tables-aspnet.png)

![Capture 16. City et CustomerId lus dans sys.columns. La taille de 200 octets correspond à nvarchar(100).](captures/16-colonne-city.png)

Depuis la racine du dépôt, dans PowerShell 7, après application des migrations :

```powershell
$p = '.\ASPCoreFirstApp\ASPCoreFirstApp.csproj'
dotnet user-secrets set 'SeedAdmin:Email' 'admin@exemple.test' --project $p
dotnet user-secrets set 'SeedAdmin:Password' (Read-Host 'Mot de passe admin' -MaskInput) --project $p
```

Les mêmes clés sont disponibles via `SeedAdmin__Email` et `SeedAdmin__Password`. La valeur du mot de passe reste dans les secrets utilisateur ou l’environnement du processus.

<!-- pagebreak -->

## 6. Validation des huit scénarios

Les traces 01 à 14 proviennent de la relance locale après le démarrage du service MongoDB sous Windows. Chaque scénario a sa propre trace HTTP, complétée par des lectures en base lorsque nécessaire. Un contrôle indépendant a terminé avec le code de sortie 0 et a rejoué l’essai Q7.

| N° | Action de test | Attendu | Observé et preuve | Statut |
| --- | --- | --- | --- | --- |
| 1 | Ouvrir `/Movie` en anonyme | Catalogue affiché sans Mes locations | 200, Inception présent et lien absent. [Trace 01](captures/01-scenario.txt). | Réussi |
| 2 | Ouvrir `/Rental/MesLocations` en anonyme | Connexion requise | 302 vers Login avec `ReturnUrl`. Formulaire 200. [Trace 02](captures/02-scenario.txt). | Réussi |
| 3 | Soumettre Register avec la ville Tunis | Compte et client créés | 302, City = Tunis, CustomerId = 1004 et rôle Customer. [Trace 03](captures/03-scenario.txt). | Réussi |
| 4 | Louer Inception depuis sa fiche | Location créée, film indisponible | 302 vers Mes locations, confirmation visible, location 1 et `IsAvailable=False`. [Trace 04](captures/04-scenario.txt). | Réussi |
| 5 | Soumettre de nouveau la demande du même client | Message métier, aucune deuxième location | Historique 200 après 302, message de refus et une seule ligne en base. [Trace 05](captures/05-scenario.txt). | Réussi |
| 6 | Ouvrir `/Genre/Create` avec le compte client | Accès refusé | 302 vers AccessDenied, page 403. [Trace 06](captures/06-scenario.txt). | Réussi |
| 7 | Se connecter comme Admin, ajouter TP4 Genre HTTP | Genre enregistré | Formulaire 200, POST 302 vers la liste 200 et genre confirmé en base. [Trace 07](captures/07-scenario.txt). | Réussi |
| 8 | Ouvrir `/UserManagement` comme Admin | E-mails et villes affichés | 200, adresse du client et Tunis visibles. [Trace 08](captures/08-scenario.txt). | Réussi |

La relance a confirmé le routage du TP1 et la projection des clients du TP2. Pour le TP3, le POST de l’avis a renvoyé 302 et la fiche a relu la note, le commentaire et les tags depuis MongoDB. La trace 12 couvre aussi le contrôle de propriété (Q11). La trace 13 confirme les compensations d’inscription (Q8) et une seule location pour deux réservations concurrentes (Q10). La trace 14 relève les migrations appliquées.

```powershell
dotnet build ASPCoreFirstApp.slnx
dotnet run --project tests/TP4.Validation -- artifacts/tp4/validation
```

Le projet de validation lance une instance HTTP locale et migre des bases LocalDB portant un préfixe propre à l’exécution. Il attend MongoDB local sur le port 27017. La variable `TP4_MONGO_URI` permet de choisir une autre instance de test. Le mode `--linq-only` se limite aux tests SQL et au conteneur DI.

<!-- pagebreak -->

### Démarrage sur une machine de développement

Le [README](../../README.md) détaille l’installation de LocalDB, de MongoDB et de `dotnet-ef` 10.0.16. Appliquer les migrations dans le terminal du compte Windows qui lancera l’application.

```powershell
$p = '.\ASPCoreFirstApp\ASPCoreFirstApp.csproj'
dotnet ef database update --project $p --context ApplicationDbContext
dotnet ef database update --project $p --context RentalDbContext
dotnet ef database update --project $p --context AppIdentityDbContext
dotnet run --project $p --launch-profile https
```

## 7. Ce qui n'a pas marché et comment je l'ai résolu

| Problème observé | Cause et correction | Résultat |
| --- | --- | --- |
| Commande `dotnet ef` indisponible | L’outil CLI manquait. Installation de `dotnet-ef` et alignement sur la version 10.0.16. | L’outil est reconnu et les migrations des trois contextes aboutissent. |
| Mot de passe administrateur refusé | La valeur saisie ne comportait pas de majuscule. Le choix d’un secret conforme à la politique Identity a résolu le refus. | L’amorçage de l’Admin de test et les scénarios 7 et 8 réussissent lors de la relance. |
| Échec du test d’avis du TP3 | Le serveur MongoDB local était indisponible. Installation de MongoDB Community Server via WinGet, puis démarrage du service `MongoDB` avec les droits administrateur. | La relance crée et relit l’avis sur le port 27017. La résolution a porté sur le service Windows. |
| NuGet a signalé Identity 10.0.15 | Identity et les paquets EF Core ont été alignés sur 10.0.16. Le package de génération a été retiré après scaffolding. | Solution compilée sans avertissement. Exécution sur ASP.NET Core Runtime 10.0.16. |
| Le générateur a rejeté `--userClass` | Cette option entre en conflit avec un contexte Identity existant. Le contexte a été indiqué seul. | Register, Login et Logout ont été générées avec ApplicationUser. |
| La migration Identity échouait dans le projet de validation | Les longueurs des clés de fournisseurs étaient fournies par l’hôte Identity et différaient lors de la construction directe du contexte. Les valeurs de 128 ont été fixées dans le modèle. | La création des sept tables réussit depuis l’hôte et dans la validation autonome. |

## 8. Conclusion

Le TP4 conserve les migrations et les fonctions des TP précédents. Le catalogue s’appuie sur des services LINQ et une séparation des stockages. La location relie un compte à son profil, protège la disponibilité lors d’écritures concurrentes et vérifie l’appartenance des détails. Les douze requêtes LINQ et les huit scénarios ont été validés. Les preuves permettent de comparer le SQL et de vérifier les comportements d’Identity sur des données locales.

Le rapport s’appuie sur l’énoncé « TP4 Layered Architecture LINQ & Identity », sur SQL Server LocalDB et sur les traces du dossier `captures/`. [Avis Microsoft sur la version Identity corrigée](https://github.com/advisories/GHSA-47j5-f64q-w7xc).
