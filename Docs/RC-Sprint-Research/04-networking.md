# Networking and latency

## Recommendation

Use one player as authoritative host for the prototype. The host owns vehicle simulation, obstacle contacts, race time and finish order. Clients send controls and render state. This simplifies simultaneous collisions and avoids requiring identical PhysX results across phones. Host failure ends the round in v1; return to the lobby with a clear message.

Unity Multiplayer Services sessions coordinate membership and network setup. Relay forwards traffic through a service; it does not simulate the game. Direct connections are an alternative when reachable. Test direct LAN and Relay separately. Do not promise offline play via cloud session creation or Relay. For internet-free play, provide local discovery or IP entry and a direct transport path, test hotspot isolation and firewall behavior. [Unity sessions](https://docs.unity.com/en-us/mps-sdk/sessions-overview), [session networking](https://docs.unity.com/en-us/mps-sdk/session-networking), [Relay](https://docs.unity.com/en-us/mps-sdk/networking/relay-servers).

## Proposed message contract

| Message | Direction | Delivery and contents |
|---|---|---|
| Layout | Host to guests | Reliable, version, layout ID, shared-frame bounds and obstacle poses |
| Ready | Guest to host | Reliable, layout ID, alignment status |
| Race start | Host to guests | Reliable, race ID, start tick, spawn assignments |
| Drive input | Guest to host | Unreliable sequenced, car ID implied by sender, sequence, client tick, steering and throttle/brake |
| Car snapshot | Host to guests | Unreliable sequenced, server tick, car ID, position, heading, velocity and steering |
| Race result | Host to guests | Reliable, race ID, finish tick and placements |

Use shared-origin coordinates in meters. Validate ownership, finite values, range and sequence. Hold the last input briefly through loss, then neutralize and brake after a timeout. Send fresh inputs regularly and include recent input redundancy if loss warrants it. Do not accept client positions or finish claims as authoritative.

## Starting rates to measure

Try 50 Hz host simulation, 30 Hz input transmission and 15–20 Hz snapshots. These are experiment settings, not measured guarantees. Buffer remote snapshots and interpolate at a small delay; begin around 100 ms and adapt to observed jitter. Extrapolate only briefly, then hold. Smooth visual corrections separately from authoritative collision state.

For the local car, first measure host round-trip behavior. Add a lightweight predicted visual state with input sequence acknowledgements and reconciliation if latency is noticeable. Replay a bounded input history from the last acknowledged state. Collision corrections can diverge, so cap visual error and snap on large errors or respawns. Do not assume NGO automatically implements full vehicle prediction.

## Project integration

The current IMultiplayerSessionBridge exposes room events and Bubble Rain broadcasts only. Introduce a transport-independent driving message interface alongside it, and implement a real session bridge. Keep LocalMockSessionBridge for solo tests. The installed Multiplayer Services package alone does not provide the project’s vehicle synchronization. Unity’s Netcode for GameObjects is one candidate for small GameObject games; evaluate package/build cost against a lightweight transport integration before adding dependencies. [Unity netcode options](https://docs.unity.com/en-us/multiplayer/netcode/netcode).

## Acceptance experiments

Log input sequence, acknowledgement, RTT, jitter, packet loss, snapshot age, correction distance and frame time. Compare host and guest steering under clean LAN, induced 50/100/200 ms RTT and 1–5% loss. Verify a simultaneous finish and head-on collision produce one outcome on all phones. Disconnect a guest and the host during a race. Report observed input-to-motion delay and bandwidth per player.
