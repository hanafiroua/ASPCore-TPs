# ASPCoreFirstApp · TP4

Application ASP.NET Core MVC de location de films. SQL Server LocalDB héberge le catalogue, les locations et les comptes Identity. MongoDB héberge les avis du TP3.

[Rapport à remettre](docs/TP4/Rapport_TP4.pdf) · [Source du rapport](docs/TP4/Rapport_TP4.md) · [Preuves de validation](docs/TP4/captures/)

## 1. Récupérer la branche TP4

```powershell
git clone --branch TP4 --single-branch https://github.com/hanafiroua/ASPCore-TPs.git
Set-Location ASPCore-TPs
```

Les commandes suivantes s’exécutent depuis la racine du dépôt, dans PowerShell 7 sous Windows. Installez le SDK .NET 10 à jour et SQL Server Express LocalDB. LocalDB est aussi disponible comme composant individuel dans Visual Studio Installer. [Télécharger .NET 10](https://dotnet.microsoft.com/fr-fr/download/dotnet/10.0) · [Installer et utiliser LocalDB](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/sqlclient-support-localdb?view=sql-server-ver16)

## 2. Préparer MongoDB et LocalDB

Dans **PowerShell ouvert en administrateur**, installez MongoDB Community Server si nécessaire. Dans l’assistant MSI, conservez l’option d’installation en tant que service et le nom `MongoDB`. [Manifeste WinGet du paquet MongoDB.Server](https://github.com/microsoft/winget-pkgs/tree/master/manifests/m/MongoDB/Server) · [Documentation du service Windows](https://www.mongodb.com/docs/manual/administration/run-mongodb-windows/)

```powershell
winget install --id MongoDB.Server --exact --source winget --interactive
Start-Service -Name MongoDB
Get-Service -Name MongoDB
Test-NetConnection -ComputerName 127.0.0.1 -Port 27017
```

Le service doit être `Running` et `TcpTestSucceeded` doit valoir `True`. L’application utilise `127.0.0.1:27017` et la base `CinemaReviews` par défaut. Un test d’avis réussi confirme aussi que le serveur accepte les lectures et écritures MongoDB.

Dans le **terminal du compte Windows qui exécutera le projet**, vérifiez l’instance LocalDB. L’application utilise l’authentification Windows sur `(localdb)\MSSQLLocalDB`.

```powershell
SqlLocalDB info MSSQLLocalDB
SqlLocalDB start MSSQLLocalDB
```

Sur un compte Windows neuf, si l’instance n’existe pas encore, créez-la avec `SqlLocalDB create MSSQLLocalDB` puis démarrez-la.

## 3. Appliquer les migrations

Installez `dotnet-ef` dans la version utilisée par le projet. Si l’outil est déjà installé dans une autre version, remplacez `install` par `update` dans la première commande.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
dotnet ef --version

$projet = '.\ASPCoreFirstApp\ASPCoreFirstApp.csproj'
dotnet restore ASPCoreFirstApp.slnx
dotnet ef database update --project $projet --context ApplicationDbContext
dotnet ef database update --project $projet --context RentalDbContext
dotnet ef database update --project $projet --context AppIdentityDbContext
```

Ces commandes préparent respectivement `CinemaDb` pour le catalogue, `CinemaRentalDb` pour les clients et locations, et `CinemaIdentityDb` pour Identity.

## 4. Configurer le compte Admin et lancer l’application

Le mot de passe doit contenir au moins **huit caractères, une majuscule et un chiffre**. User Secrets conserve ses valeurs sur la machine de développement. Le profil `https` active l’environnement `Development`, qui charge ces paramètres. Le compte administrateur est créé au démarrage s’il n’existe pas encore.

```powershell
$projet = '.\ASPCoreFirstApp\ASPCoreFirstApp.csproj'
dotnet user-secrets set 'SeedAdmin:Email' (Read-Host 'E-mail Admin') --project $projet
dotnet user-secrets set 'SeedAdmin:Password' (Read-Host 'Mot de passe Admin' -MaskInput) --project $projet
dotnet dev-certs https --trust
dotnet run --project $projet --launch-profile https
```

Ouvrez le [catalogue local](https://localhost:7214/Movie). Créez un compte client avec une ville pour essayer la location depuis la fiche d’un film disponible. Connectez-vous avec le compte Admin configuré ci-dessus pour tester la création d’un genre et la liste des utilisateurs.

Les variables d’environnement `SeedAdmin__Email` et `SeedAdmin__Password` sont aussi prises en charge. Pour une autre instance de base, surchargez `ConnectionStrings:DefaultConnection`, `ConnectionStrings:DefaultConnection2`, `ConnectionStrings:IdentityConnection` ou `MongoDb:ConnectionString` dans User Secrets.

## 5. Reproduire la validation

Gardez le service MongoDB démarré et lancez les commandes suivantes dans un terminal ordinaire. Le validateur démarre sa propre instance HTTP, applique les migrations à des bases de test et utilise des comptes fictifs. Il affiche les résultats et écrit les traces dans le dossier indiqué.

```powershell
dotnet build ASPCoreFirstApp.slnx
dotnet run --project tests/TP4.Validation -- artifacts/tp4/validation
```

Pour une instance de test sur un autre port, renseignez `TP4_MONGO_URI`. La variable `TP4_SQL_SERVER` permet de choisir un autre serveur SQL avec authentification Windows. Le compte qui exécute le validateur doit pouvoir y créer les bases de test.
