using Microsoft.AspNetCore.Http.HttpResults;
using StudyHelper.Api.Notes;
using StudyHelper.Models;
using StudyHelper.Services;
using StudyHelper.Validators;

namespace StudyHelper.Endpoints;

public static class NotesEndpoints
{
    public static WebApplication MapNotes(this WebApplication app)
    {
        app.MapGet("/api/notes", async Task<Ok<IReadOnlyList<NoteResponse>>> (
            INoteService noteService,
            CancellationToken cancellationToken) =>
        {
            var notes = await noteService.GetAllAsync(cancellationToken);
            return TypedResults.Ok(notes);
        })
        .WithName("GetNotes")
        .WithSummary("Get all notes")
        .WithDescription("Returns all notes sorted alphabetically by title using Ukrainian collation.")
        .Produces<IReadOnlyList<NoteResponse>>(StatusCodes.Status200OK);

        app.MapPost("/api/notes/{id:int}/questions",
            async Task<IResult> (
                int id,
                INoteService noteService,
                AiService aiService,
                ILogger<AiService> logger,
                CancellationToken cancellationToken) =>
            {
                var note = await noteService.GetByIdAsync(id, cancellationToken);
                if (note is null)
                {
                    return TypedResults.NotFound();
                }

                if (note.Text.Length > 4000)
                {
                    return Results.BadRequest("Text is too long");
                }

                try
                {
                    var questions = await aiService.GetQuestionsAsync(note.Text, cancellationToken);
                    return TypedResults.Ok(questions);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "AI endpoint ai-1 failed for note {NoteId}", id);
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }
            })
            .WithName("GenerateNoteQuestions")
            .WithSummary("Generate control questions for a note")
            .WithDescription("Generates exactly five Ukrainian control questions based only on the note text.")
            .Produces<QuestionsResult>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status503ServiceUnavailable)
            .RequireRateLimiting("ai");

        app.MapPost("/api/notes", async Task<Results<Created<NoteResponse>, ValidationProblem>> (
            CreateNoteRequest request,
            INoteService noteService,
            CancellationToken cancellationToken) =>
        {
            var newNote = new Note
            {
                Title = request.Title ?? string.Empty,
                Text = request.Text ?? string.Empty
            };

            if (!NoteValidator.IsValid(newNote))
            {
                return TypedResults.ValidationProblem(NoteValidator.GetValidationErrors(newNote));
            }

            var note = await noteService.CreateAsync(newNote.Title, newNote.Text, cancellationToken);
            return TypedResults.Created($"/api/notes/{note.Id}", note);
        })
        .WithName("CreateNote")
        .WithSummary("Create a note")
        .WithDescription("Creates a note when its title is provided and its text contains at least 10 characters.")
        .Produces<NoteResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        app.MapPut("/api/notes/{id:int}", async Task<Results<Ok<NoteResponse>, NotFound, ValidationProblem>> (
            int id,
            UpdateNoteRequest request,
            INoteService noteService,
            CancellationToken cancellationToken) =>
        {
            var updatedNote = new Note
            {
                Title = request.Title ?? string.Empty,
                Text = request.Text ?? string.Empty
            };

            if (!NoteValidator.IsValid(updatedNote))
            {
                return TypedResults.ValidationProblem(NoteValidator.GetValidationErrors(updatedNote));
            }

            var note = await noteService.UpdateAsync(id, updatedNote.Title, updatedNote.Text, cancellationToken);
            return note is null ? TypedResults.NotFound() : TypedResults.Ok(note);
        })
        .WithName("UpdateNote")
        .WithSummary("Update a note")
        .WithDescription("Updates a note when it exists and the title and text meet validation requirements.")
        .Produces<NoteResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        app.MapDelete("/api/notes/{id:int}", async Task<Results<NoContent, NotFound>> (
            int id,
            INoteService noteService,
            CancellationToken cancellationToken) =>
        {
            var deleted = await noteService.DeleteAsync(id, cancellationToken);
            return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
        })
        .WithName("DeleteNote")
        .WithSummary("Delete a note")
        .WithDescription("Deletes the note with the specified ID.")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
