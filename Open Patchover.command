#!/bin/bash
cd "$(dirname "$0")"
bash "./eng/open-patchover.sh"
status=$?
if [[ $status -ne 0 ]]; then
  echo
  read -r -p "按回车键关闭 / Press Return to close " _
fi
exit $status
