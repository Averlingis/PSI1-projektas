using Microsoft.EntityFrameworkCore;

using PSI1.Api.Models;

namespace PSI1.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizScore> QuizScores => Set<QuizScore>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Email and username must be unique. The indexes also make the duplicate checks fast.
        modelBuilder.Entity<User>(b =>
        {
            b.HasIndex(u => u.Email).IsUnique();
            b.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<Quiz>(b =>
        {
            b.Property(q => q.Title).HasMaxLength(Quiz.MaxTitleLength);
            b.Property(q => q.Description).HasMaxLength(Quiz.MaxDescriptionLength);

            // Questions is computed from questions (ordered by Position), so it isn't mapped.
            b.Ignore(q => q.Questions);
            
            // A question can't exist without its quiz, so deleting a quiz deletes its questions.
            b.HasMany<Question>("questions").WithOne().HasForeignKey("QuizId").IsRequired();
            // Every quiz query loads the questions. Queries that don't need them call IgnoreAutoIncludes().
            b.Navigation("questions").AutoInclude();

            // Deleting a user deletes their quizzes.
            b.HasOne<User>().WithMany().HasForeignKey(q => q.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Question>(b =>
        {
            b.ToTable("Questions");
            b.Property(q => q.QuestionText).HasMaxLength(Question.MaxQuestionTextLength);

            b.HasIndex("QuizId", nameof(Question.Position)).IsUnique();

            // Options is computed from optionRows, so it isn't mapped.
            b.Ignore(q => q.Options);

            // Answer options are saved as rows in their own table. A row can't exist without its question.
            b.HasMany<AnswerOptionRow>("optionRows").WithOne().HasForeignKey("QuestionId").IsRequired();
            // Options are built from these rows, so they are always loaded with the question.
            b.Navigation("optionRows").AutoInclude();
        });

        modelBuilder.Entity<AnswerOptionRow>(b =>
        {
            b.ToTable("AnswerOptions");
            b.Property(a => a.OptionText).HasMaxLength(AnswerOption.MaxOptionTextLength);
        });

        // One score per user and quiz. Deleting the quiz or the user deletes the score.
        modelBuilder.Entity<QuizScore>(b =>
        {
            b.HasIndex(s => new { s.UserId, s.QuizId }).IsUnique();
            b.HasOne<Quiz>().WithMany().HasForeignKey(s => s.QuizId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);

            // Answers is computed from answerRows, so it isn't mapped.
            b.Ignore(s => s.Answers);

            b.HasMany<QuestionAnswer>("answerRows").WithOne().HasForeignKey(a => a.QuizScoreId);
            // Answers are built from these rows, so they are always loaded with the score.
            b.Navigation("answerRows").AutoInclude();
        });

        modelBuilder.Entity<QuestionAnswer>(b =>
        {
            b.ToTable("QuestionAnswers");
            b.HasIndex(a => new { a.QuizScoreId, a.QuestionIndex }).IsUnique();
        });

        // A user can unlock each achievement only once. Deleting the user deletes their achievements.
        modelBuilder.Entity<UserAchievement>(b =>
        {
            b.HasIndex(a => new { a.UserId, a.Achievement }).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}