namespace Linguibuddy.Helpers;

/// <summary>
///     Stored progress label used by the object-relational, object, and document schemas.
///     The learning flow still reads the spaced-repetition fields on <see cref="Models.Flashcard"/>.
/// </summary>
public enum FlashcardStage
{
    New = 0,
    Learning = 1,
    Review = 2,
    Mastered = 3
}
