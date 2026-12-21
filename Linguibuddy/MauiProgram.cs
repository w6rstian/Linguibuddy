using System.ClientModel;
using System.Reflection;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Media;
using DeepL;
using Firebase.Auth;
using Firebase.Auth.Providers;
using Firebase.Auth.Repository;
using Linguibuddy.Data;
using Linguibuddy.Data.Mongo;
using Linguibuddy.Data.ObjectDb;
using Linguibuddy.Helpers;
using Linguibuddy.Interfaces;
using Linguibuddy.Repositories;
using Linguibuddy.Repositories.Mongo;
using Linguibuddy.Repositories.ObjectDb;
using Linguibuddy.Resources.Strings;
using Linguibuddy.Services;
using Linguibuddy.ViewModels;
using Linguibuddy.Views;
using LocalizationResourceManager.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using OpenAI;
using OpenAI.Chat;
using PexelsDotNetSDK.Api;
using Plugin.Maui.Audio;

namespace Linguibuddy;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseLocalizationResourceManager(settings =>
            {
                settings.RestoreLatestCulture(true);
                settings.AddResource(AppResources.ResourceManager);
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        var assembly = Assembly.GetExecutingAssembly();

        using var stream = assembly.GetManifestResourceStream("Linguibuddy.appsettings.json");
        if (stream == null) throw new Exception("Nie znaleziono pliku appsettings.json w zasobach.");

        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        var settings = JObject.Parse(json);

        var deeplApiKey = settings["DEEPL_API_KEY"]?.ToString();
        if (string.IsNullOrEmpty(deeplApiKey))
            throw new Exception("Nie znaleziono klucza DEEPL_API_KEY w JSON.");

        var githubToken = settings["GITHUB_TOKEN"]?.ToString();
        if (string.IsNullOrEmpty(githubToken))
            throw new Exception("Nie znaleziono klucza GITHUB_TOKEN w JSON.");

        var pexelsApiKey = settings["PEXELS_API_KEY"]?.ToString();
        if (string.IsNullOrEmpty(pexelsApiKey))
            throw new Exception("Nie znaleziono klucza PEXELS_API_KEY w JSON.");

        RegisterDatabase(builder);

        builder.Services.AddTransient<MainPage, MainViewModel>();
        builder.Services.AddTransient<DictionaryPage, DictionaryViewModel>();
        builder.Services.AddTransient<FlashcardsPage, FlashcardsViewModel>();
        builder.Services.AddTransient<CollectionsPage, CollectionsViewModel>();
        builder.Services.AddTransient<CollectionDetailsPage, CollectionDetailsViewModel>();
        builder.Services.AddTransient<SignInPage, SignInViewModel>();
        builder.Services.AddTransient<SignUpPage, SignUpViewModel>();
        builder.Services.AddTransient<AchievementsPage, AchievementsViewModel>();
        builder.Services.AddTransient<SettingsPage, SettingsViewModel>();
        builder.Services.AddTransient<AudioQuizPage, AudioQuizViewModel>();
        builder.Services.AddTransient<MiniGamesPage, MiniGamesViewModel>();
        builder.Services.AddTransient<ImageQuizPage, ImageQuizViewModel>();
        builder.Services.AddTransient<SentenceQuizPage, SentenceQuizViewModel>();
        builder.Services.AddTransient<HangmanPage, HangmanViewModel>();
        builder.Services.AddTransient<SpeakingQuizPage, SpeakingQuizViewModel>();
        builder.Services.AddTransient<LeaderboardPage, LeaderboardViewModel>();
        builder.Services.AddTransientPopup<WordCollectionPopup, WordCollectionPopupViewModel>();

        //var deepLKey = Environment.GetEnvironmentVariable("DEEPL_API_KEY");
        //var openAiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        //var githubAiKey = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        var deepLKey = deeplApiKey;
        var githubAiKey = githubToken;

        builder.Services.AddSingleton(AudioManager.Current);
        builder.Services.AddSingleton(SpeechToText.Default);

        builder.Services.AddSingleton(new DeepLClient(deepLKey));
        builder.Services.AddSingleton<IDeepLClientWrapper, DeepLClientWrapper>();
        builder.Services.AddSingleton<IDeepLTranslationService, DeepLTranslationService>();

        builder.Services.AddSingleton(sp => new ChatClient(
            "openai/gpt-4.1-mini",
            new ApiKeyCredential(githubAiKey),
            new OpenAIClientOptions { Endpoint = new Uri("https://models.github.ai/inference") }));

        builder.Services.AddSingleton<IOpenAiClientWrapper, OpenAiClientWrapper>();
        builder.Services.AddSingleton<IOpenAiService, OpenAiService>();

        builder.Services.AddTransient<MockDataSeeder>();
        builder.Services.AddTransient<ICollectionService, CollectionService>();
        builder.Services.AddTransient<ISpacedRepetitionService, SpacedRepetitionService>();
        builder.Services.AddTransient<IAchievementService, AchievementService>();
        // Database repositories are registered in RegisterDatabase.
        builder.Services.AddTransient<ILearningService, LearningService>();
        builder.Services.AddTransient<IAuthService, FirebaseAuthService>();
        builder.Services.AddTransient<IAppUserService, AppUserService>();
        builder.Services.AddTransient<IScoringService, ScoringService>();


        builder.Services.AddHttpClient<IDictionaryApiService, DictionaryApiService>(client =>
        {
            client.BaseAddress = new Uri("https://api.dictionaryapi.dev/api/v2/entries/en/");
        });

        builder.Services.AddSingleton<PexelsClient>(sp => new PexelsClient(pexelsApiKey));
        builder.Services.AddSingleton<IPexelsClientWrapper, PexelsClientWrapper>();
        builder.Services.AddSingleton<IPexelsImageService, PexelsImageService>();

        builder.Services.AddSingleton(new FirebaseAuthClient(new FirebaseAuthConfig
        {
            ApiKey = "AIzaSyDzvckq_urVWkkgHCTbgeDK3MTHq6GzFmk",
            AuthDomain = "linguibuddy.web.app",
            Providers = new FirebaseAuthProvider[]
            {
                new EmailProvider()
            },
            UserRepository = new FileUserRepository("Linguibuddy")
        }));

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
            // WinUI starts this on the UI thread. Running the initializer there deadlocks
            // when ObjectDB resumes an async continuation on that same blocked thread.
            Task.Run(() => initializer.InitializeAsync()).GetAwaiter().GetResult();
        }

        return app;
    }

    private static void RegisterDatabase(MauiAppBuilder builder)
    {
        var storage = FileSystem.AppDataDirectory;
        var requested = DatabaseSelection.Read(storage);
        var settings = DatabaseSettings.Load();
        var active = requested;
        string? warning = null;

        try
        {
            // Starting a local server can take several seconds. Do that off the WinUI thread.
            settings = Task.Run(() => ProbeProvider(active, storage, settings)).GetAwaiter().GetResult();
            RegisterProvider(builder, active, storage, settings);
        }
        catch (Exception ex)
        {
            warning = $"{DatabaseProviderNames.DisplayName(requested)} is unavailable ({ex.Message}). SQLite is in use.";
            active = DatabaseProvider.Sqlite;
            RegisterProvider(builder, active, storage, settings);
        }

        builder.Services.AddSingleton<IDatabaseSelection>(new DatabaseSelection(storage, active, warning));
    }

    private static DatabaseSettings ProbeProvider(DatabaseProvider provider, string storage, DatabaseSettings settings)
    {
        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                var postgreSql = LocalDatabaseLauncher.EnsurePostgreSql(settings.PostgreSql, storage);
                ProbePostgreSql(postgreSql);
                return new DatabaseSettings
                {
                    PostgreSql = postgreSql,
                    MongoDb = settings.MongoDb,
                    MongoDatabase = settings.MongoDatabase
                };
            case DatabaseProvider.MongoDb:
                var mongoDb = LocalDatabaseLauncher.EnsureMongo(settings.MongoDb, storage);
                ProbeMongo(mongoDb);
                return new DatabaseSettings
                {
                    PostgreSql = settings.PostgreSql,
                    MongoDb = mongoDb,
                    MongoDatabase = settings.MongoDatabase
                };
            case DatabaseProvider.ObjectDb:
                // The live context is opened once in RegisterProvider. A probe open
                // would keep the Windows file lock and prevent that second open.
                break;
        }

        return settings;
    }

    private static void RegisterProvider(MauiAppBuilder builder, DatabaseProvider provider, string storage,
        DatabaseSettings settings)
    {
        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                builder.Services.AddDbContext<DataContext>(options =>
                    options.UseNpgsql(settings.PostgreSql, npgsql =>
                    {
                        npgsql.MapEnum<DifficultyLevel>("difficulty_level");
                        npgsql.MapEnum<AchievementUnlockType>("achievement_unlock_type");
                        npgsql.MapEnum<FlashcardStage>("flashcard_progress");
                    }));
                RegisterEfRepositories(builder);
                break;

            case DatabaseProvider.ObjectDb:
                var objectDb = new ObjectDbContext(Path.Combine(storage, "objectdb"));
                builder.Services.AddSingleton(objectDb);
                builder.Services.AddSingleton<IDatabaseInitializer, ObjectDbInitializer>();
                builder.Services.AddSingleton<ICollectionRepository, ObjectDbCollectionRepository>();
                builder.Services.AddSingleton<IDictionaryWordRepository, ObjectDbDictionaryWordRepository>();
                builder.Services.AddSingleton<IUserAccountRepository, ObjectDbUserAccountRepository>();
                builder.Services.AddSingleton<IAppUserRepository, ObjectDbAppUserRepository>();
                builder.Services.AddSingleton<IAchievementRepository, ObjectDbAchievementRepository>();
                builder.Services.AddSingleton<IUserLearningDayRepository, ObjectDbUserLearningDayRepository>();
                break;

            case DatabaseProvider.MongoDb:
                var mongo = new MongoDatabase(settings.MongoDb, settings.MongoDatabase);
                builder.Services.AddSingleton(mongo);
                builder.Services.AddSingleton<IDatabaseInitializer, MongoDatabaseInitializer>();
                builder.Services.AddSingleton<ICollectionRepository, MongoCollectionRepository>();
                builder.Services.AddSingleton<IDictionaryWordRepository, MongoDictionaryWordRepository>();
                builder.Services.AddSingleton<IUserAccountRepository, MongoUserAccountRepository>();
                builder.Services.AddSingleton<IAppUserRepository, MongoAppUserRepository>();
                builder.Services.AddSingleton<IAchievementRepository, MongoAchievementRepository>();
                builder.Services.AddSingleton<IUserLearningDayRepository, MongoUserLearningDayRepository>();
                break;

            default:
                var dbPath = Path.Combine(storage, "database.db");
                builder.Services.AddDbContext<DataContext>(options => options.UseSqlite($"Data Source={dbPath}"));
                RegisterEfRepositories(builder);
                break;
        }
    }

    private static void RegisterEfRepositories(MauiAppBuilder builder)
    {
        builder.Services.AddTransient<IDatabaseInitializer, EfDatabaseInitializer>();
        builder.Services.AddTransient<ICollectionRepository, EfCollectionRepository>();
        builder.Services.AddTransient<IDictionaryWordRepository, EfDictionaryWordRepository>();
        builder.Services.AddTransient<IUserAccountRepository, EfUserAccountRepository>();
        builder.Services.AddTransient<IAppUserRepository, AppUserRepository>();
        builder.Services.AddTransient<IAchievementRepository, AchievementRepository>();
        builder.Services.AddTransient<IUserLearningDayRepository, UserLearningDayRepository>();
    }

    private static void ProbePostgreSql(string connectionString)
    {
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connectionString) { Timeout = 3 };
        using var connection = new Npgsql.NpgsqlConnection(settings.ConnectionString);
        connection.Open();
    }

    private static void ProbeMongo(string connectionString)
    {
        var clientSettings = MongoDB.Driver.MongoClientSettings.FromConnectionString(connectionString);
        clientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
        var client = new MongoDB.Driver.MongoClient(clientSettings);
        client.GetDatabase("admin").RunCommand<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument("ping", 1));
    }
}