# .iacagent

State the tool keeps about this project. It is yours: nothing here is written to git unless
you choose to commit it, and the tool writes no `.gitignore` of its own.

| File | Kind | If you delete it |
|---|---|---|
| `context/project.json` | mixed | the root module you chose is lost; the rest is re-read |
| `context/requirements.json` | declared | the current reading of your request is lost |
| `context/decisions.md` | declared | the tool will re-ask what you already answered |

`project.json` is mostly a cache of reading your `.tf` files, refreshed whenever they change.
The one part that is not is the root module: if this path holds more than one Terraform
project, it remembers which one you chose. `iacagent init --reset` discards that too.

`requirements.json` is what the orchestrator understood your request to mean, and the brief
every other agent works from. Read it when the output is not what you expected: the gap is
usually there rather than in the Terraform.

`decisions.md` is append-only. Every question asked, answer given and default assumed, with
the run that produced it. Committing it gives whoever reviews the Terraform the reason it
looks the way it does.

No credential is ever written here.