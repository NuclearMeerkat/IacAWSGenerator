using IacAgent.Host.Analyse;

namespace IacAgent.Host.Tests.Analyse;

/// <summary>
/// The handoff from analyse to generate. A finding becomes a request the orchestrator plans and the
/// gates check, never a patch applied behind them, and a stale one is refused rather than acted on.
/// </summary>
public sealed class FixReaderTests
{
    private const string Terraform = """
        resource "aws_s3_bucket" "uploads" {
          bucket = "legacy-uploads"
        }

        resource "aws_sqs_queue" "events" {}
        """;

    [Fact]
    public void Read_NoAnalysis_SaysToRunOne()
    {
        InDirectory(directory =>
        {
            var result = FixReader.Read(directory, "F1");

            Assert.Null(result.Request);
            Assert.Contains("iacagent analyse", result.Problem!, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Read_KnownFinding_StatesTheProblemAndNotThePatch()
    {
        InDirectory(directory =>
        {
            Analyse(directory);

            var request = FixReader.Read(directory, "F1").Request!;

            Assert.Contains("Resolve this finding", request.Prompt, StringComparison.Ordinal);
            Assert.Contains("allows public ACLs", request.Prompt, StringComparison.Ordinal);
            Assert.Contains("CKV_AWS_53", request.Prompt, StringComparison.Ordinal);
            Assert.Contains("main.tf:1", request.Prompt, StringComparison.Ordinal);
            Assert.DoesNotContain("aws_s3_bucket_public_access_block", request.Prompt, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// Choosing a finding is what authorises changing the resources around it, which moves them out
    /// of "report only" in the ownership rules.
    /// </summary>
    [Fact]
    public void Read_KnownFinding_AuthorisesTheAddressesInThatFile()
    {
        InDirectory(directory =>
        {
            Analyse(directory);

            var request = FixReader.Read(directory, "F1").Request!;

            Assert.Equal(["aws_s3_bucket.uploads", "aws_sqs_queue.events"], request.Named);
        });
    }

    [Fact]
    public void Read_IdIsCaseInsensitive()
    {
        InDirectory(directory =>
        {
            Analyse(directory);

            Assert.NotNull(FixReader.Read(directory, "f1").Request);
        });
    }

    [Fact]
    public void Read_UnknownId_ListsWhatThereIs()
    {
        InDirectory(directory =>
        {
            Analyse(directory);

            var result = FixReader.Read(directory, "F9");

            Assert.Null(result.Request);
            Assert.Contains("F1", result.Problem!, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// Ids are positional within an analysis, so after an edit F1 may point at different code.
    /// Renumbering silently would act on something the user never read.
    /// </summary>
    [Fact]
    public void Read_TerraformChangedSince_RefusesAndAsksForAFreshAnalysis()
    {
        InDirectory(directory =>
        {
            Analyse(directory);
            File.WriteAllText(Path.Combine(directory, "main.tf"), Terraform + "\nresource \"aws_sns_topic\" \"alerts\" {}\n");

            var result = FixReader.Read(directory, "F1");

            Assert.Null(result.Request);
            Assert.Contains("has changed since that analysis", result.Problem!, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Read_NoTerraform_SaysThereIsNothingToFix()
    {
        InDirectory(directory =>
        {
            Directory.CreateDirectory(Path.Combine(directory, ".iacagent", "context"));
            File.WriteAllText(Path.Combine(directory, ".iacagent", "context", "findings.json"), """{"schemaVersion":1,"hash":"x","findings":[]}""");

            var result = FixReader.Read(directory, "F1");

            Assert.Null(result.Request);
            Assert.Contains("no Terraform here", result.Problem!, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Read_UnreadableAnalysis_SaysToRunAnalyseAgain()
    {
        InDirectory(directory =>
        {
            Directory.CreateDirectory(Path.Combine(directory, ".iacagent", "context"));
            File.WriteAllText(Path.Combine(directory, ".iacagent", "context", "findings.json"), "{not json");

            var result = FixReader.Read(directory, "F1");

            Assert.Null(result.Request);
            Assert.Contains("could not be read", result.Problem!, StringComparison.Ordinal);
        });
    }

    /// <summary>Writes a findings.json of the shape analyse produces, without running the scanners.</summary>
    private static void Analyse(string directory)
    {
        File.WriteAllText(Path.Combine(directory, "main.tf"), Terraform);
        var project = Host.Terraform.ConfigurationReader.Read(directory)!;
        var document = new FindingsDocument
        {
            AnalysedAtUtc = "2026-12-09T00:00:00Z",
            Hash = Host.Terraform.ConfigurationHash.Of(project.Directory, project.Files),
            Findings =
            [
                new FindingDocument("F1", "security", "HIGH", "main.tf", 1, "CKV_AWS_53", "S3 bucket allows public ACLs."),
                new FindingDocument("F2", "security", "LOW", "main.tf", 5, "CKV_AWS_27", "SQS queue is unencrypted."),
            ],
        };
        var context = Path.Combine(directory, ".iacagent", "context");
        Directory.CreateDirectory(context);
        File.WriteAllText(
            Path.Combine(context, "findings.json"),
            System.Text.Json.JsonSerializer.Serialize(document, FindingsJson.TypeInfo));
    }

    private static void InDirectory(Action<string> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-").FullName;
        try
        {
            test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
