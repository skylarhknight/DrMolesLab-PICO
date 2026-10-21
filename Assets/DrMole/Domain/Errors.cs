namespace DrMole.Domain
{
    // Expected, recoverable failures (docs/CONTRACTS.md <events_and_errors>).
    public enum ErrorCode
    {
        None,
        NotFound,
        InvalidGraph,
        StaleRevision,
        UnsupportedStructure,
        UnverifiedContent,
        UnsupportedOperation,
        UnsupportedCapability,
        OutOfRange,
        PermissionDenied,
        TrackingUnavailable,
        SaveFailed,
        CorruptSave,
        UnsupportedSaveVersion,
        Cancelled,
    }
}
