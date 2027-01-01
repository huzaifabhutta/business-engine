namespace Engine.Storage.Sync;

/// <summary>Which tables are copied to the cloud.</summary>
internal static class SyncedTables
{
    /// <summary>The tables of the engine, in the order of a complete copy: what others refer to comes first, and closed days come last.</summary>
    public static IReadOnlyList<string> Engine { get; } =
    [
        "site_settings", "site_nodes", "devices", "items", "item_descriptions", "sold_out", "contacts", "documents", "document_lines", "document_payments", "document_tax", "invoice_states", "received_payments",
        "tax_connections", "tax_submissions", "tax_exchanges", "orders", "cash_entries",
        "stock_entries", "customer_entries", "receipt_issues", "payment_slips", "exception_entries", "jobs", "events", "audit_entries", "audit_ends", "day_closings",
        "cash_closings", "owner_questions", "site_health",
    ];

    /// <summary>The tables that never leave the computer, and why.</summary>
    public static IReadOnlyDictionary<string, string> OnlyHere { get; } = new Dictionary<string, string>
    {
        ["commands"] = "It recognises repeats, and only the computer that got the command needs that.",
        ["counters"] = "A new computer counts on under a number of its own.",
        ["staff_pins"] = "PINs are secret.",
        ["sign_in_locks"] = "They end after minutes.",
        ["sign_ins"] = "Codes for signing in are secret.",
        ["outbox"] = "It is the list itself.",
        ["sync_state"] = "It is about the connection.",
        ["site_licence"] = "It is for one computer. A new one gets its own.",
        ["sync_sites"] = "It belongs to the cloud.",
        ["issued_licences"] = "It belongs to the cloud.",
        ["site_recovery_keys"] = "They are secret, and a new computer makes its own.",
        ["settings_versions"] = "It belongs to the cloud.",
        ["settings_changes"] = "It belongs to the cloud.",
        ["order_requests"] = "It belongs to the cloud.",
        ["waiting_requests"] = "The cloud has them already.",
        ["customer_calls"] = "It belongs to the cloud. A site only has a copy of what is open.",
        ["owner_answers"] = "It belongs to the cloud.",
        ["settlements"] = "It belongs to the cloud.",
        ["settlement_decisions"] = "It belongs to the cloud.",
        ["settlement_terms"] = "It belongs to the cloud.",
        ["online_accounts"] = "It belongs to the cloud.",
        ["online_invitations"] = "It belongs to the cloud.",
        ["online_receipts"] = "It belongs to the cloud.",
        ["connection_codes"] = "It belongs to the cloud.",
        ["support_permissions"] = "It belongs to the cloud.",
        ["support_visits"] = "It belongs to the cloud.",
        ["discount_approvals"] = "The exception of the sale says who approved it.",
        ["cash_offers"] = "It ends within minutes, and the cash itself is in the entries.",
        ["page_layouts"] = "It is only about how pages look. A site and the cloud each keep their own.",
        ["structure_steps"] = "It is about the program.",
    };
}
