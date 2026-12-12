using Microsoft.EntityFrameworkCore;
using Quiz.DomainLayer.Entities;

namespace Quiz.PersistenceLayer.DbContexts;

public class QuizDbContext : DbContext
{
    public QuizDbContext(DbContextOptions<QuizDbContext> options)
        : base(options)
    {
    }

    public DbSet<DomainLayer.Entities.Quiz> Quizzes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var quiz = modelBuilder.Entity<DomainLayer.Entities.Quiz>();
        quiz.Ignore(q => q.CurrentQuestion);

        // The API can return the same question ID in different quiz attempts.
        quiz.OwnsMany(q => q.Questions, questions =>
        {
            questions.WithOwner().HasForeignKey("QuizAttemptId");
            questions.HasKey("QuizAttemptId", nameof(Question.Id));
            questions.Property(q => q.Id).ValueGeneratedOnAdd();
        });
    }
}
