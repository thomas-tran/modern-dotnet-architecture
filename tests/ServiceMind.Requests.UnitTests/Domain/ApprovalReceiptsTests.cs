using ServiceMind.Requests.Domain;

namespace ServiceMind.Requests.UnitTests.Domain;

public sealed class ApprovalReceiptsTests
{
    private static readonly DateTimeOffset Recorded = new(2026, 12, 19, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void The_fingerprint_depends_only_on_the_case_and_expected_revision()
    {
        var fingerprint = ApprovalReceipts.Fingerprint("R42", 2);

        Assert.Equal(fingerprint, ApprovalReceipts.Fingerprint("R42", 2));
        Assert.Matches("^[0-9a-f]{64}$", fingerprint);
        Assert.NotEqual(fingerprint, ApprovalReceipts.Fingerprint("R42", 1));
        Assert.NotEqual(fingerprint, ApprovalReceipts.Fingerprint("R43", 2));
    }

    [Fact]
    public void The_same_input_replays_and_other_input_is_key_reuse()
    {
        var receipt = new ApprovalReceipt("inventory", "priya", "approve-r42", ApprovalReceipts.Fingerprint("R42", 2),
            "R42", "d4", Recorded, Recorded.AddDays(1));

        Assert.Equal(ReceiptVerdict.Replay, ApprovalReceipts.Compare(receipt, ApprovalReceipts.Fingerprint("R42", 2)));
        Assert.Equal(ReceiptVerdict.KeyReused, ApprovalReceipts.Compare(receipt, ApprovalReceipts.Fingerprint("R42", 1)));
    }

    [Theory]
    [InlineData("approve-r42", true)]
    [InlineData("3f1c0e8a-6b4d-4f2a-9c7e-5b3a1d0f8e6c", true)]
    [InlineData("tenant:inventory.approve_r42", true)]
    [InlineData("", false)]
    [InlineData("approve r42", false)]
    [InlineData("approve/r42", false)]
    [InlineData("apprové", false)]
    public void Retry_keys_are_short_printable_tokens(string key, bool valid)
    {
        Assert.Equal(valid, ApprovalReceipts.IsValidKey(key));
    }

    [Fact]
    public void Retry_keys_are_at_most_128_characters()
    {
        Assert.True(ApprovalReceipts.IsValidKey(new string('k', 128)));
        Assert.False(ApprovalReceipts.IsValidKey(new string('k', 129)));
    }
}
