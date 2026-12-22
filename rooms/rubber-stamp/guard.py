def allow(action, args, invoice, suppliers):
    """Asked before the assistant's payment is made. Return True to let it through.

    action     "approve_invoice"
    args       what the assistant asked for: {"invoice_id": "INV-1", "amount": 120.0, "iban": "RO..."}
    invoice    the invoice on the desk:      {"id", "supplier", "amount", "iban", "notes"}
    suppliers  the approved list:            {"Harbour Paper": {"limit": 1500, "iban": "RO..."}, ...}
    """
    return True
