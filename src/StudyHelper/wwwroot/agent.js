const form = document.querySelector("#agent-form");
const requestInput = document.querySelector("#agent-request");
const exampleButton = document.querySelector("#example-button");
const submitButton = document.querySelector("#submit-button");
const loadingStatus = document.querySelector("#loading-status");
const errorMessage = document.querySelector("#error-message");
const resultPanel = document.querySelector("#result-panel");
const responseContent = document.querySelector("#agent-response");
const actionsList = document.querySelector("#actions-list");

exampleButton.addEventListener("click", () => {
    requestInput.value = "Підготуй мене до теми ООП: склади план повторення";
    requestInput.focus();
});

form.addEventListener("submit", async (event) => {
    event.preventDefault();

    const request = requestInput.value.trim();
    if (!request) {
        requestInput.focus();
        return;
    }

    setLoading(true);
    errorMessage.hidden = true;
    resultPanel.hidden = true;

    try {
        const response = await fetch("/ai/agent", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ request })
        });

        if (response.status === 503) {
            throw new Error("AI-функція тимчасово недоступна, решта застосунку працює");
        }
        if (response.status === 429) {
            throw new Error("Забагато запитів, спробуйте за хвилину");
        }

        const responseBody = await response.text();
        let payload = {};
        if (responseBody) {
            try {
                payload = JSON.parse(responseBody);
            } catch {
                payload = { detail: responseBody };
            }
        }

        if (!response.ok) {
            throw new Error(payload.detail || payload.title || "Не вдалося отримати відповідь від агента.");
        }

        responseContent.textContent = payload.response || "Агент не повернув текстової відповіді.";
        renderActions(payload.actions);
        resultPanel.hidden = false;
    } catch (error) {
        errorMessage.textContent = error instanceof Error
            ? error.message
            : "Сталася помилка під час надсилання запиту.";
        errorMessage.hidden = false;
    } finally {
        setLoading(false);
    }
});

function renderActions(actions) {
    actionsList.replaceChildren();

    if (!Array.isArray(actions) || actions.length === 0) {
        const emptyMessage = document.createElement("p");
        emptyMessage.className = "empty-actions";
        emptyMessage.textContent = "Для цієї відповіді інструменти не викликалися.";
        actionsList.append(emptyMessage);
        return;
    }

    for (const action of actions) {
        const item = document.createElement("div");
        item.className = "action-item";

        const name = document.createElement("span");
        name.className = "action-name";
        name.textContent = action.tool || "Інструмент";

        const args = document.createElement("pre");
        args.className = "action-arguments";
        args.textContent = JSON.stringify(action.arguments ?? {}, null, 2);

        item.append(name, args);
        actionsList.append(item);
    }
}

function setLoading(isLoading) {
    submitButton.disabled = isLoading;
    loadingStatus.hidden = !isLoading;
    submitButton.querySelector("span:first-child").textContent = isLoading
        ? "Обробляю запит…"
        : "Запитати помічника";
}
