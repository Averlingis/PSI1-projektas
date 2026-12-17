<!-- Made with AI -->

# Quiz class diagram

```mermaid
classDiagram
  class Quiz {
    +int Id
    +string Title
    +string? Description
    +Category Category
    +Language Language
    +int? OwnerId
    +bool IsPublic
    +IReadOnlyList~Question~ Questions
    +Equals(Quiz? other) bool
  }
  class IEquatable~Quiz~ {
    <<interface>>
  }
  class Question {
    +int Id
    +string QuestionText
    +int Position
    +IReadOnlyList~AnswerOption~ Options
    ~AssignPosition(int position)
  }
  class AnswerOption {
    <<readonly struct>>
    +string OptionText
    +bool IsCorrect
  }
  class AnswerOptionRow {
    <<db row>>
    +int Id
    +string OptionText
    +bool IsCorrect
  }
  class QuizScore {
    +int Id
    +int UserId
    +int QuizId
    +IReadOnlyDictionary~int,bool~ Answers
    +RecordAnswer(int questionIndex, bool isCorrect)
    +GetFirstUnansweredIndex(int questionCount) int?
    +GetLatestAnswerId() int?
  }
  class QuestionAnswer {
    <<db row>>
    +int Id
    +int QuizScoreId
    +int QuestionIndex
    +bool IsCorrect
  }
  class User {
    +int Id
    +string Email
    +string Username
    +string PasswordHash
    +string ProfilePictureFilename
    +Language? LearningLanguage
    +int CurrentStreak
    +DateOnly? LastActivityDate
    +RecordActivity(DateOnly today)
    +GetCurrentStreak(DateOnly today) int
  }
  class UserAchievement {
    +int Id
    +int UserId
    +Achievement Achievement
    +DateTimeOffset UnlockedAt
  }
  class Category {
    <<enumeration>>
  }
  class Language {
    <<enumeration>>
  }
  class Achievement {
    <<enumeration>>
  }
  Quiz ..|> IEquatable~Quiz~
  Quiz "1" *-- "3..100" Question
  Question "1" *-- "2..8" AnswerOptionRow
  Question ..> AnswerOption : Options built from rows
  QuizScore "1" *-- "0..*" QuestionAnswer
  QuizScore "0..*" --> "1" Quiz
  QuizScore "0..*" --> "1" User
  UserAchievement "0..*" --> "1" User
  Quiz "0..*" --> "0..1" User : owner
  Quiz --> Category
  Quiz --> Language
  User --> Language
  UserAchievement --> Achievement
```

`AnswerOptionRow` and `QuestionAnswer` are database rows. EF Core cannot store a struct collection or a dictionary directly, so `Question.Options` and `QuizScore.Answers` are built from these rows.

A user has at most one `QuizScore` per quiz and can unlock each achievement only once (unique indexes in `AppDbContext`).

Deleting a user deletes their quizzes, scores and achievements. Deleting a quiz deletes its questions and scores.