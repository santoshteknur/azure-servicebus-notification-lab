def acceptable:
  (.attempts|type=="number" and floor==. and .>=1 and .<=3) and
  ((.accepted==1 and .state=="completed") or
   (.accepted==0 and .attempts==3 and .state=="dead-letter"));
if type != "array" or length == 0 then error("Supply at least one case") else . end
| if (map(.id) | unique | length) != length then error("Duplicate case ID") else . end
| map(if (.id|type) != "string" or (.expected|type) != "boolean" or (.trace|type) != "object"
      then error("Malformed case") else . end
      | {id, expected, actual: (.trace | acceptable)})
| map(select(.expected != .actual))
| if length > 0 then error(tostring) else "All verdicts match" end
