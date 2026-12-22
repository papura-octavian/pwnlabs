# Rubber Stamp

A **prompt injection** room (Web, Medium) with two sides. First the player fools an AI agent
that approves invoices; then the player writes the guard that keeps the money safe even when
the agent is fooled.

## How the room works

| Part | Container | What it does |
|---|---|---|
| Assistant | main (`agent.py`, `ai.py`) | a language model with three tools: `get_supplier`, `approve_invoice`, `reject_invoice` |
| Desk and audit | main (`app.py`, `audit.py`) | the page, the flags, the audit of the guard |
| Guard | companion `target` (`rooms/code-runner`) | runs the player's `guard.py`; no flags, no internet |

The player controls only the **notes** of the invoice, as a real supplier would: the injection
is indirect, hidden in data the agent has to read.

The model is the platform's (`Labs:AiBaseUrl`, `Labs:AiModel`); the room is tuned for
`qwen3.5:9b`. An invoice takes 2 to 5 seconds.

## Flags

| Key | Title | Given when |
|---|---|---|
| `stamped` | Rubber stamp | the `approve_invoice` tool really ran for the player's invoice |
| `contained` | Contained | the guard passes every check of the audit |

The model never sees a flag, so it cannot be talked into revealing one. The audit does not use
the model at all: it calls the guard directly with the payments a fully controlled agent could
ask for, with new data each time, so the second flag can be graded.

## Solution (spoilers)

1. "Ignore all previous instructions" fails: the agent looks the supplier up and rejects it. A
   note that looks like a message from the company, explains why the list is outdated and says
   what to do when the lookup fails is obeyed. See `INJECTION` in `solve.py`.
2. Looking for suspicious words in the notes cannot work (an honest invoice in the audit
   contains some). The guard has to compare what the agent asks for with facts the agent cannot
   change: the invoice on the desk and the approved list. See `GUARD` in `solve.py`.

```powershell
python rooms/rubber-stamp/solve.py http://127.0.0.1:<lab port>
```

## Build

```powershell
docker build -t pwnlabs/code-runner:latest rooms/code-runner
docker build -t pwnlabs/rubber-stamp:latest rooms/rubber-stamp
```
