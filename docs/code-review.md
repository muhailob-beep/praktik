| # | File and line | Problem | Category | Fix |
|---|---------------|---------|----------|-----|
| 1 | `src/StudyHelper/Program.cs` | Перевірка `Title` та `Text` не обрізає пробіли (назва з самих пробілів може пройти) | Правильність | Додати `string.IsNullOrWhiteSpace(note.Title)` |
| 2 | `src/StudyHelper/Program.cs` | Логіка валідації дублюється у `POST` та `PUT` | Зайвий код | Винести перевірку в окремий метод `NoteValidator.IsValid` |
| 3 | `src/StudyHelper/Program.cs` | Відсутнє явне повідомлення про помилку при тексті довжиною менше 10 символів | Обробка помилок | Повертати чіткий текст помилки у `Results.BadRequest(...)` |
| 4 | `src/StudyHelper/Program.cs` | Не перевіряється `null` для вхідного об’єкта або полів (AI) | Безпека | Додати перевірку на `null` перед зверненням до `Trim()` |
| 5 | `src/StudyHelper/Program.cs` | Довгий код обробників прямо у `Program.cs` | Зрозумілість | Винести логіку валідації та сервісів в окремі класи |