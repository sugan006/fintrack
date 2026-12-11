namespace FinTrack.Api.Entities;

public enum AccountType { Cash, Bank, Savings }
public enum CategoryType { Income, Expense }
public enum TransactionType { Income, Expense, TransferIn, TransferOut }

// Who the user is in the app.
public enum UserRole { User, Admin }

// Where the user is in the access approval flow.
public enum AccessStatus { Pending, Approved, Rejected, Revoked }