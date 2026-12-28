#!/usr/bin/env python3
"""Fails if less than 95% of the decision branches of Engine.Core are tested (QLT-4)."""
import pathlib
import sys
import xml.etree.ElementTree as ET

LIMIT = 95.0
reports = list(pathlib.Path(sys.argv[1]).rglob("*.xml"))
if len(reports) != 1:
    sys.exit(f"Expected one coverage report, found {len(reports)}")
package = next((p for p in ET.parse(reports[0]).iter("package") if p.get("name") == "Engine.Core"), None)
if package is None:
    sys.exit("The coverage report does not contain Engine.Core")
branches = float(package.get("branch-rate")) * 100
print(f"Engine.Core: {branches:.1f}% of branches tested, limit {LIMIT:.0f}%")
sys.exit(branches < LIMIT)
