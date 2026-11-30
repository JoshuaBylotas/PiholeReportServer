-- The most recent lookups one client made, newest first. Answers "what did
-- this device just ask for", which the volume-ranked client-detail does not.
-- Matches the stable client_mac first, and the raw IP for a device with no
-- known MAC; see client-detail.sql and docs/09 for why the MAC is preferred.
SELECT TOP (@top)
       q.ts                                               AS ts_utc,
       q.domain,
       COALESCE(dt.type_text, CONCAT('type ', q.type))    AS query_type,
       COALESCE(ds.status_text, q.status_text)            AS status,
       q.forward                                          AS upstream,
       q.reply_time                                       AS reply_seconds,
       q.client                                           AS client_ip,
       q.client_mac,
       q.client_hostname
FROM dbo.PiholeQueries AS q
     LEFT JOIN dbo.DimStatus AS ds ON ds.status = q.status
     LEFT JOIN dbo.DimType   AS dt ON dt.type   = q.type
WHERE (q.client_mac = @client OR q.client = @client)
  AND q.ts >= @from
  AND q.ts <  @to
ORDER BY q.ts DESC, q.id DESC;