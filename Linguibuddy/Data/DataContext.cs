using Linguibuddy.Helpers;
using Linguibuddy.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Npgsql.EntityFrameworkCore.PostgreSQL;

namespace Linguibuddy.Data;

public class DataContext : DbContext
{
    public DataContext(DbContextOptions<DataContext> options) : base(options)
    {
    }

    public DbSet<DictionaryWord> DictionaryWords { get; set; }
    public DbSet<WordCollection> WordCollections { get; set; }
    public DbSet<CollectionItem> CollectionItems { get; set; }
    public DbSet<Achievement> Achievements { get; set; }
    public DbSet<UserAchievement> UserAchievements { get; set; }
    public DbSet<AppUser> AppUsers { get; set; }
    public DbSet<UserLearningDay> UserLearningDays { get; set; }

    public DbSet<Flashcard> Flashcards { get; set; }
    //public DbSet<Phonetic> Phonetics { get; set; }
    //public DbSet<Meaning> Meanings { get; set; }
    //public DbSet<Definition> Definitions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // usuniecie słowa z bazy usunie powiązane znaczenia i fonetyki
        modelBuilder.Entity<DictionaryWord>()
            .HasMany(w => w.Meanings)
            .WithOne()
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<DictionaryWord>()
            .HasMany(w => w.Phonetics)
            .WithOne()
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Meaning>()
            .HasMany(m => m.Definitions)
            .WithOne()
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Definition>()
            .Property(e => e.Synonyms)
            .HasConversion(
                v => JsonConvert.SerializeObject(v),
                v => JsonConvert.DeserializeObject<List<string>>(v) ?? new List<string>());

        modelBuilder.Entity<Definition>()
            .Property(e => e.Antonyms)
            .HasConversion(
                v => JsonConvert.SerializeObject(v),
                v => JsonConvert.DeserializeObject<List<string>>(v) ?? new List<string>());

        // usunięcie kolekcji usunie elementy kolekcji z bazy
        modelBuilder.Entity<WordCollection>()
            .HasMany(c => c.Items)
            .WithOne(f => f.Collection)
            .HasForeignKey(f => f.CollectionId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Achievement>()
            .HasKey(e => e.Id);

        modelBuilder.Entity<Achievement>()
            .HasData(AchievementSeed.All);

        modelBuilder.Entity<UserAchievement>()
            .HasKey(ua => ua.Id);

        modelBuilder.Entity<UserAchievement>()
            .HasOne(ua => ua.AppUser)
            .WithMany(u => u.UserAchievements)
            .HasForeignKey(ua => ua.AppUserId);

        modelBuilder.Entity<UserAchievement>()
            .HasOne(ua => ua.Achievement)
            .WithMany(a => a.UserAchievements)
            .HasForeignKey(ua => ua.AchievementId);

        modelBuilder.Entity<UserLearningDay>()
            .HasKey(uld => uld.Id);

        modelBuilder.Entity<UserLearningDay>()
            .HasOne(uld => uld.AppUser)
            .WithMany(au => au.LearningDays)
            .HasForeignKey(uld => uld.AppUserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserLearningDay>()
            .Property(x => x.AppUserId)
            .IsRequired();

        modelBuilder.Entity<UserLearningDay>()
            .HasIndex(x => new { x.AppUserId, x.Date })
            .IsUnique();

        modelBuilder.Entity<UserLearningDay>()
            .Property(x => x.Date)
            .HasColumnType("date");

        if (Database.IsNpgsql())
            ConfigurePostgreSql(modelBuilder);
        else
            ConfigureSqliteShape(modelBuilder);
    }

    private static void ConfigureSqliteShape(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WordCollection>().Ignore(c => c.GameStatistics);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.SavedWordData);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.FlashcardStage);
    }

    private static void ConfigurePostgreSql(ModelBuilder modelBuilder)
    {
        // MapEnum on the provider options creates these types in the public schema.
        // HasPostgresEnum's first string argument is the schema, so it is not used here.

        modelBuilder.Entity<AppUser>()
            .Property(u => u.DifficultyLevel)
            .HasColumnType("difficulty_level");

        modelBuilder.Entity<Achievement>()
            .Property(a => a.UnlockCondition)
            .HasColumnType("achievement_unlock_type");

        modelBuilder.Entity<Definition>()
            .Property(e => e.Synonyms)
            .HasConversion((Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter?)null)
            .HasColumnType("text[]");

        modelBuilder.Entity<Definition>()
            .Property(e => e.Antonyms)
            .HasConversion((Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter?)null)
            .HasColumnType("text[]");

        modelBuilder.Entity<WordCollection>().Ignore(c => c.AudioBestScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.AudioLastScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.AudioLastPlayed);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.ImageBestScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.ImageLastScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.ImageLastPlayed);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SentenceBestScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SentenceLastScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SentenceLastPlayed);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SpeakingBestScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SpeakingLastScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.SpeakingLastPlayed);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.HangmanBestScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.HangmanLastScore);
        modelBuilder.Entity<WordCollection>().Ignore(c => c.HangmanLastPlayed);

        modelBuilder.Entity<WordCollection>().OwnsOne(c => c.GameStatistics, statistics =>
        {
            statistics.ToJson("GameStatistics");
            statistics.OwnsOne(s => s.AudioQuiz);
            statistics.OwnsOne(s => s.ImageQuiz);
            statistics.OwnsOne(s => s.SentenceQuiz);
            statistics.OwnsOne(s => s.SpeakingQuiz);
            statistics.OwnsOne(s => s.Hangman);
        });

        modelBuilder.Entity<CollectionItem>().Ignore(i => i.Word);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.Phonetic);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.Audio);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.ImageUrl);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.PartOfSpeech);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.DefinitionId);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.Definition);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.Example);
        modelBuilder.Entity<CollectionItem>().Ignore(i => i.SavedTranslation);

        modelBuilder.Entity<CollectionItem>()
            .Property(i => i.FlashcardStage)
            .HasColumnName("FlashcardProgress")
            .HasColumnType("flashcard_progress");

        modelBuilder.Entity<CollectionItem>().OwnsOne(i => i.SavedWordData, saved =>
        {
            saved.ToJson("SavedWordData");
        });

        modelBuilder.Entity<CollectionItem>()
            .HasOne(i => i.FlashcardProgress)
            .WithOne(f => f.Item)
            .HasForeignKey<Flashcard>(f => f.CollectionItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SyncPostgreSqlDocuments();
        NormalizePostgreSqlDates();
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        HydratePostgreSqlDocuments();
        return result;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        SyncPostgreSqlDocuments();
        NormalizePostgreSqlDates();
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        HydratePostgreSqlDocuments();
        return result;
    }

    public void HydratePostgreSqlDocuments()
    {
        if (!Database.IsNpgsql()) return;

        foreach (var entry in ChangeTracker.Entries<WordCollection>())
            entry.Entity.GameStatistics?.ApplyTo(entry.Entity);

        foreach (var entry in ChangeTracker.Entries<CollectionItem>())
        {
            entry.Entity.SavedWordData?.ApplyTo(entry.Entity);
            if (entry.Entity.FlashcardProgress != null)
                entry.Entity.FlashcardStage = StageFor(entry.Entity.FlashcardProgress);
        }
    }

    private void NormalizePostgreSqlDates()
    {
        if (!Database.IsNpgsql()) return;

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
                continue;

            foreach (var property in entry.Properties)
            {
                var clrType = Nullable.GetUnderlyingType(property.Metadata.ClrType) ?? property.Metadata.ClrType;
                if (clrType != typeof(DateTime) || property.CurrentValue is not DateTime date)
                    continue;
                if (date.Kind == DateTimeKind.Utc)
                    continue;

                // DateTime equality ignores Kind, so the EF setter can keep the original Local value.
                var utc = DateTime.SpecifyKind(date, DateTimeKind.Utc);
                property.Metadata.PropertyInfo?.SetValue(entry.Entity, utc);
                property.CurrentValue = utc;
            }
        }
    }

    private void SyncPostgreSqlDocuments()
    {
        if (!Database.IsNpgsql()) return;

        foreach (var entry in ChangeTracker.Entries<WordCollection>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
                entry.Entity.GameStatistics = GameStatistics.From(entry.Entity);
        }

        foreach (var entry in ChangeTracker.Entries<CollectionItem>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged)
            {
                if (entry.State == EntityState.Unchanged && entry.Entity.SavedWordData?.Word == entry.Entity.Word)
                    continue;

                entry.Entity.SavedWordData = SavedWordData.From(entry.Entity);
                if (entry.Entity.FlashcardProgress != null)
                    entry.Entity.FlashcardStage = StageFor(entry.Entity.FlashcardProgress);
                if (entry.State == EntityState.Unchanged)
                    entry.State = EntityState.Modified;
            }
        }
    }

    internal static FlashcardStage StageFor(Flashcard flashcard)
    {
        if (flashcard.Repetitions <= 0) return FlashcardStage.New;
        if (flashcard.Interval < 7) return FlashcardStage.Learning;
        if (flashcard.Interval < 21) return FlashcardStage.Review;
        return FlashcardStage.Mastered;
    }
}