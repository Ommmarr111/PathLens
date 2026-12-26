-- PathLens platform database: path function (Baseline §4.1; decisions.md D-021, D-091).
-- topology_path(src_node, dst_node) returns the ordered hops of the shortest directional path:
--   hop_no, link_id, from_node, egress_interface, ingress_interface, to_node, capacity_mbps
-- Only routers can be transit nodes. No row = no path (unknown node, same node, or not connected).
-- Of several shortest paths it takes the one whose link IDs come first, compared as text from the first hop on.
--
-- It counts the hops from the destination backwards, one ring of nodes at a time, and then walks from the source along
-- falling distances. Every node is looked at once, so a network with many alternative ways stays fast.

CREATE OR REPLACE FUNCTION topology_path(src_node text, dst_node text)
RETURNS TABLE (
    hop_no            integer,
    link_id           text,
    from_node         text,
    egress_interface  text,
    ingress_interface text,
    to_node           text,
    capacity_mbps     integer
)
LANGUAGE plpgsql
STABLE
AS $$
#variable_conflict use_column
DECLARE
    seen  text[] := ARRAY[dst_node];    -- nodes with a known distance to dst_node ...
    hops  integer[] := ARRAY[0];        -- ... and that distance, at the same position
    ring  text[] := ARRAY[dst_node];    -- the nodes found last
    depth integer := 0;
    here  text := src_node;
BEGIN
    IF src_node = dst_node THEN
        RETURN;
    END IF;

    WHILE src_node <> ALL (seen) LOOP
        depth := depth + 1;
        SELECT array_agg(DISTINCT far.node_id) INTO ring
        FROM interface near
        JOIN link l ON near.id IN (l.a_interface_id, l.b_interface_id)
        JOIN interface far ON far.id IN (l.a_interface_id, l.b_interface_id) AND far.id <> near.id
        JOIN node n ON n.id = far.node_id
        WHERE near.node_id = ANY (ring)
          AND far.node_id <> ALL (seen)
          AND (n.type = 'router' OR n.id = src_node);
        IF ring IS NULL THEN
            RETURN;
        END IF;
        seen := seen || ring;
        hops := hops || array_fill(depth, ARRAY[cardinality(ring)]);
    END LOOP;

    FOR step IN 1..depth LOOP
        SELECT step, l.id, near.node_id, near.id, far.id, far.node_id, l.capacity_mbps
        INTO hop_no, link_id, from_node, egress_interface, ingress_interface, to_node, capacity_mbps
        FROM interface near
        JOIN link l ON near.id IN (l.a_interface_id, l.b_interface_id)
        JOIN interface far ON far.id IN (l.a_interface_id, l.b_interface_id) AND far.id <> near.id
        WHERE near.node_id = here
          AND hops[array_position(seen, far.node_id)] = depth - step
        ORDER BY l.id
        LIMIT 1;
        RETURN NEXT;
        here := to_node;
    END LOOP;
END
$$;
