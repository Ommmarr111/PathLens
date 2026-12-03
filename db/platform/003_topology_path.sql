-- PathLens platform database: path function (Baseline §4.1; decisions.md D-021).
-- topology_path(src_node, dst_node) returns the ordered hops of the shortest directional path:
--   hop_no, link_id, from_node, egress_interface, ingress_interface, to_node, capacity_mbps
-- Only routers can be transit nodes. A node is never visited twice. No row = no path
-- (unknown node, same node, or not connected). Ties (none in topology v6) are broken by link IDs.

CREATE FUNCTION topology_path(src_node text, dst_node text)
RETURNS TABLE (
    hop_no            integer,
    link_id           text,
    from_node         text,
    egress_interface  text,
    ingress_interface text,
    to_node           text,
    capacity_mbps     integer
)
LANGUAGE sql
STABLE
AS $$
WITH RECURSIVE
    -- Each link in both directions.
    edge AS (
        SELECT l.id AS e_link, ia.node_id AS e_from, l.a_interface_id AS e_egress,
               l.b_interface_id AS e_ingress, ib.node_id AS e_to, l.capacity_mbps AS e_capacity
        FROM link l
        JOIN interface ia ON ia.id = l.a_interface_id
        JOIN interface ib ON ib.id = l.b_interface_id
        UNION ALL
        SELECT l.id, ib.node_id, l.b_interface_id, l.a_interface_id, ia.node_id, l.capacity_mbps
        FROM link l
        JOIN interface ia ON ia.id = l.a_interface_id
        JOIN interface ib ON ib.id = l.b_interface_id
    ),
    walk (w_node, w_links, w_nodes, w_depth) AS (
        SELECT n.id, ARRAY[]::text[], ARRAY[n.id], 0
        FROM node n
        WHERE n.id = src_node AND src_node <> dst_node
        UNION ALL
        SELECT e.e_to, w.w_links || e.e_link, w.w_nodes || e.e_to, w.w_depth + 1
        FROM walk w
        JOIN edge e ON e.e_from = w.w_node
        JOIN node here ON here.id = w.w_node
        WHERE e.e_to <> ALL (w.w_nodes)                          -- no loops
          AND w.w_node <> dst_node                               -- stop at the destination
          AND (w.w_depth = 0 OR here.type = 'router')            -- only routers are transit nodes
    ),
    best AS (
        SELECT w_links, w_nodes
        FROM walk
        WHERE w_node = dst_node
        ORDER BY w_depth, w_links
        LIMIT 1
    )
SELECT h.ord::integer, e.e_link, e.e_from, e.e_egress, e.e_ingress, e.e_to, e.e_capacity
FROM best
CROSS JOIN LATERAL unnest(best.w_links) WITH ORDINALITY AS h (link, ord)
JOIN edge e ON e.e_link = h.link
           AND e.e_from = best.w_nodes[h.ord]
           AND e.e_to = best.w_nodes[h.ord + 1]
ORDER BY h.ord;
$$;
