# Checkpoint A Development Sales Order numbering

The Development host uses `SO-` followed by a decimal sequence padded to at least six digits. Sales owns one durable counter per Company and allocates it in the same serializable SQL transaction as the Sales Order. Committed counter values cannot be decreased or deleted. The stored number's UTF-8 bytes are its ordinal equality key; the existing Company-scoped unique hash index fails closed on a collision. Rolled-back allocations do not own a number. This choice does not configure a production issuer or authorize any action.
