using IacAgent.Host.Benchmark;

namespace IacAgent.Host.Tests.Benchmark;

public sealed class TrivyAdvisoryTests
{
    [Fact]
    public void Read_AccessBlockFamily_CollapsesToOneAdvisory()
    {
        const string json = """
            {
              "Results": [
                {
                  "Misconfigurations": [
                    { "ID": "AWS-0086", "Title": "acl", "Severity": "HIGH", "Status": "FAIL", "CauseMetadata": { "Resource": "aws_s3_bucket.logs", "StartLine": 4 } },
                    { "ID": "AWS-0087", "Title": "policy", "Severity": "HIGH", "Status": "FAIL", "CauseMetadata": { "Resource": "aws_s3_bucket.logs", "StartLine": 4 } },
                    { "ID": "AWS-0091", "Title": "ignore", "Severity": "HIGH", "Status": "FAIL", "CauseMetadata": { "Resource": "aws_s3_bucket.logs", "StartLine": 4 } },
                    { "ID": "AWS-0093", "Title": "restrict", "Severity": "HIGH", "Status": "FAIL", "CauseMetadata": { "Resource": "aws_s3_bucket.logs", "StartLine": 4 } },
                    { "ID": "AWS-0132", "Title": "customer managed key", "Severity": "HIGH", "Status": "FAIL", "CauseMetadata": { "Resource": "aws_s3_bucket.logs", "StartLine": 4 } }
                  ]
                }
              ]
            }
            """;

        var issues = TrivyAdvisory.Read(json);

        Assert.Equal(2, issues.Count);
        Assert.All(issues, issue => Assert.False(issue.IsBlocking));
        Assert.Contains(issues, issue => issue.RuleId == "AWS-0086" && issue.Message.Contains("aws_s3_bucket_public_access_block", StringComparison.Ordinal));
        Assert.Contains(issues, issue => issue.RuleId == "AWS-0132");
    }
}
