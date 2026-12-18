# StudyHelper

A web application for students to manage study notes with built-in AI features for quiz generation, RAG-based Q&A, and revision planning.

## Features

- CRUD management for study notes.
- **AI-1:** Generate five quiz questions from a note.
- **AI-2:** Ask questions using saved notes as RAG context.
- **AI-3:** Get revision help from an AI agent with `get_today`, `search_notes`, and `create_note` tools.
- **Reliability and security:** HTTP resilience with timeouts, retries, and a circuit breaker; rate limiting (10 requests/minute); structured token and duration logging; prompt-injection protection using tagged data and `SECURITY` rules; and a development-only evaluation endpoint at `/ai/eval` (reported pass rate: 5/5).

## Tech stack

- C# and ASP.NET Core Minimal APIs (.NET 10)
- PostgreSQL with pgvector
- Ollama for local LLM and embedding models
- Microsoft.Extensions.Http.Resilience
- xUnit

## How to run

Prerequisites: .NET 10 SDK, Ollama with `qwen3:4b-instruct` and `embeddinggemma`, and PostgreSQL with pgvector configured through `ConnectionStrings:Rag`.

1. Start Ollama locally at `127.0.0.1:11434`.
2. Run the application from the repository root:

   ```sh
   dotnet run --project src/StudyHelper/StudyHelper.csproj
   ```

The web app is available at `http://localhost:5094` with the default HTTP launch profile.

## Tests

```sh
dotnet test tests/StudyHelper.Tests/StudyHelper.Tests.csproj
```

## What I learned

- Integrating local LLMs with ASP.NET Core and generating structured output.
- Building RAG pipelines and AI agents with tool calling.
- Hardening AI features against failures, abuse, and prompt injection.

## Author

Mykhailo Beleviat - [GitHub](https://github.com/muhailob-beep) - [Portfolio](https://muhailob-beep.github.io)
