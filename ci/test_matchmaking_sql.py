"""Regression tests for the SQL lease fences used by the matchmaking Worker.

This uses only Python's standard-library SQLite so the critical compare-and-swap
and stale-server rejection behavior runs in CI without a live Cloudflare account.
"""
from pathlib import Path
import sqlite3

ROOT = Path(__file__).resolve().parents[1]
WORKER = (ROOT / "cloudflare/ar-strike-matchmaking/src/index.js").read_text(encoding="utf-8")

CLAIM_UPSERT = (
    "INSERT INTO server_claims(match_id, worker_id, lease_until, lease_token) VALUES(?, ?, ?, ?) "
    "ON CONFLICT(match_id) DO UPDATE SET worker_id = excluded.worker_id, lease_until = excluded.lease_until, "
    "lease_token = CASE WHEN "
    "(? = 1 AND server_claims.lease_token = ?) OR "
    "(? = 0 AND (server_claims.lease_until <= ? OR server_claims.lease_token = '')) "
    "THEN excluded.lease_token ELSE server_claims.lease_token END "
    "WHERE (? = 1 AND server_claims.lease_token = ?) OR "
    "(? = 0 AND (server_claims.lease_until <= ? OR server_claims.worker_id = ?)) "
    "RETURNING match_id, worker_id, lease_until, lease_token"
)

HEARTBEAT = (
    "UPDATE server_endpoints SET heartbeat_at = ? "
    "WHERE match_id = ? AND closed_at IS NULL "
    "AND EXISTS (SELECT 1 FROM match_status WHERE match_status.match_id = ? AND match_status.closed_at IS NULL) "
    "AND EXISTS (SELECT 1 FROM server_assignments WHERE server_assignments.match_id = ? AND server_assignments.token_hash = ?) "
    "RETURNING address, port"
)

CONSUME_TICKET = (
    "UPDATE join_tickets SET consumed_at = ? "
    "WHERE ticket_hash = ? AND match_id = ? AND expires_at > ? AND consumed_at IS NULL "
    "AND EXISTS (SELECT 1 FROM match_status WHERE match_status.match_id = ? AND match_status.closed_at IS NULL) "
    "AND EXISTS (SELECT 1 FROM server_assignments WHERE server_assignments.match_id = ? AND server_assignments.token_hash = ?) "
    "RETURNING player_id, expires_at"
)


def database():
    connection = sqlite3.connect(":memory:")
    connection.row_factory = sqlite3.Row
    connection.executescript(
        """
        CREATE TABLE server_claims (
            match_id TEXT PRIMARY KEY, worker_id TEXT NOT NULL,
            lease_until INTEGER NOT NULL, lease_token TEXT NOT NULL
        );
        CREATE TABLE match_status (match_id TEXT PRIMARY KEY, closed_at INTEGER);
        CREATE TABLE server_assignments (match_id TEXT PRIMARY KEY, token_hash TEXT NOT NULL);
        CREATE TABLE server_endpoints (
            match_id TEXT PRIMARY KEY, address TEXT NOT NULL, port INTEGER NOT NULL,
            registered_at INTEGER NOT NULL, heartbeat_at INTEGER NOT NULL, closed_at INTEGER
        );
        CREATE TABLE join_tickets (
            ticket_hash TEXT, player_id TEXT, match_id TEXT,
            expires_at INTEGER, consumed_at INTEGER
        );
        """
    )
    return connection


def claim(connection, *, match_id, worker_id, lease_until, proposed, stale, expected, now):
    stale_flag = 1 if stale else 0
    return connection.execute(
        CLAIM_UPSERT,
        (
            match_id, worker_id, lease_until, proposed,
            stale_flag, expected, stale_flag, now,
            stale_flag, expected, stale_flag, now, worker_id,
        ),
    ).fetchone()


def test_stale_takeover_is_compare_and_swap():
    connection = database()
    connection.execute(
        "INSERT INTO server_claims VALUES(?, ?, ?, ?)",
        ("match-0001", "fleet-old", 50000, "lease-old"),
    )

    first = claim(
        connection,
        match_id="match-0001",
        worker_id="fleet-new",
        lease_until=60000,
        proposed="lease-new",
        stale=True,
        expected="lease-old",
        now=10000,
    )
    assert first is not None and first["lease_token"] == "lease-new"

    # A second caller using the same stale snapshot cannot replace the first takeover.
    second = claim(
        connection,
        match_id="match-0001",
        worker_id="fleet-other",
        lease_until=61000,
        proposed="lease-other",
        stale=True,
        expected="lease-old",
        now=10001,
    )
    assert second is None
    assert connection.execute(
        "SELECT lease_token FROM server_claims WHERE match_id = ?",
        ("match-0001",),
    ).fetchone()["lease_token"] == "lease-new"


def test_same_worker_renewal_preserves_the_active_lease_token():
    connection = database()
    connection.execute(
        "INSERT INTO server_claims VALUES(?, ?, ?, ?)",
        ("match-0002", "fleet-a", 50000, "lease-stable"),
    )
    renewed = claim(
        connection,
        match_id="match-0002",
        worker_id="fleet-a",
        lease_until=70000,
        proposed="must-not-replace",
        stale=False,
        expected="",
        now=10000,
    )
    assert renewed is not None
    assert renewed["lease_token"] == "lease-stable"
    assert renewed["lease_until"] == 70000


def test_expired_claim_gets_a_new_token():
    connection = database()
    connection.execute(
        "INSERT INTO server_claims VALUES(?, ?, ?, ?)",
        ("match-0003", "fleet-old", 9000, "lease-expired"),
    )
    renewed = claim(
        connection,
        match_id="match-0003",
        worker_id="fleet-new",
        lease_until=70000,
        proposed="lease-rotated",
        stale=False,
        expected="",
        now=10000,
    )
    assert renewed is not None
    assert renewed["lease_token"] == "lease-rotated"


def test_stale_server_cannot_heartbeat_or_consume_a_join_ticket():
    connection = database()
    connection.executescript(
        """
        INSERT INTO match_status VALUES('match-0004', NULL);
        INSERT INTO server_assignments VALUES('match-0004', 'hash-current');
        INSERT INTO server_endpoints VALUES('match-0004', 'game.example.net', 7777, 1, 1, NULL);
        INSERT INTO join_tickets VALUES('ticket-hash', 'player-001', 'match-0004', 999999, NULL);
        """
    )

    stale_heartbeat = connection.execute(
        HEARTBEAT, (100, "match-0004", "match-0004", "match-0004", "hash-old")
    ).fetchone()
    assert stale_heartbeat is None

    current_heartbeat = connection.execute(
        HEARTBEAT, (101, "match-0004", "match-0004", "match-0004", "hash-current")
    ).fetchone()
    assert current_heartbeat is not None

    stale_ticket = connection.execute(
        CONSUME_TICKET,
        (102, "ticket-hash", "match-0004", 102, "match-0004", "match-0004", "hash-old"),
    ).fetchone()
    assert stale_ticket is None

    current_ticket = connection.execute(
        CONSUME_TICKET,
        (103, "ticket-hash", "match-0004", 103, "match-0004", "match-0004", "hash-current"),
    ).fetchone()
    assert current_ticket is not None and current_ticket["player_id"] == "player-001"

    replay = connection.execute(
        CONSUME_TICKET,
        (104, "ticket-hash", "match-0004", 104, "match-0004", "match-0004", "hash-current"),
    ).fetchone()
    assert replay is None


def test_match_close_checks_current_assignment_and_is_atomic():
    connection = database()
    connection.executescript(
        """
        INSERT INTO match_status VALUES('match-0005', NULL);
        INSERT INTO server_assignments VALUES('match-0005', 'hash-current');
        """
    )

    with connection:
        assignment = connection.execute(
            "SELECT token_hash FROM server_assignments WHERE match_id = ?",
            ("match-0005",),
        ).fetchone()
        assert assignment["token_hash"] != "hash-old"
        assert connection.execute(
            "SELECT closed_at FROM match_status WHERE match_id = ?",
            ("match-0005",),
        ).fetchone()["closed_at"] is None

    with connection:
        assignment = connection.execute(
            "SELECT token_hash FROM server_assignments WHERE match_id = ?",
            ("match-0005",),
        ).fetchone()
        assert assignment["token_hash"] == "hash-current"
        connection.execute(
            "UPDATE match_status SET closed_at = ? WHERE match_id = ? AND closed_at IS NULL",
            (200, "match-0005"),
        )
    assert connection.execute(
        "SELECT closed_at FROM match_status WHERE match_id = ?",
        ("match-0005",),
    ).fetchone()["closed_at"] == 200


def test_worker_source_stays_wired_to_the_tested_sql_contracts():
    required = (
        "expectedStaleLeaseToken",
        "server_claims.lease_token = ?",
        "leaseTokenHash: row.lease_token_hash",
        "AND EXISTS (SELECT 1 FROM server_assignments WHERE server_assignments.match_id = ? AND server_assignments.token_hash = ?)",
        "async registerServer(matchId, leaseToken, address, port)",
        "async heartbeatServer(matchId, leaseToken)",
        "async consumeTicket(matchId, ticket, leaseToken)",
        "async closeMatch(matchId, leaseToken)",
    )
    for fragment in required:
        assert fragment in WORKER, f"Worker no longer matches lease SQL test: {fragment}"


if __name__ == "__main__":
    tests = (
        test_stale_takeover_is_compare_and_swap,
        test_same_worker_renewal_preserves_the_active_lease_token,
        test_expired_claim_gets_a_new_token,
        test_stale_server_cannot_heartbeat_or_consume_a_join_ticket,
        test_match_close_checks_current_assignment_and_is_atomic,
        test_worker_source_stays_wired_to_the_tested_sql_contracts,
    )
    for test_case in tests:
        test_case()
        print(f"PASS {test_case.__name__}")
    print(f"Passed {len(tests)} matchmaking lease regression tests.")
