# Terraform

Runs external tools through `IProcessRunner`. Gates and `doctor` call that interface. Tests pass a fake runner.

On Windows the runner searches `PATHEXT`, so `checkov.cmd` is found when its directory is on `PATH`. On Linux and macOS it looks for an executable file with the exact name. A `terraform` child gets `TF_PLUGIN_CACHE_DIR` when that variable is unset, under `iacagent/plugin-cache` in the user's local data folder (`%LOCALAPPDATA%` on Windows, usually `~/.local/share` on Linux).

Replace the runner by registering another `IProcessRunner`. Do not add a second cloud. This tool never runs `terraform apply` or `terraform destroy`.
