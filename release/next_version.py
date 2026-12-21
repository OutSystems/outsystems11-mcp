"""Next release version from the newest vX.Y.Z tag and the release labels of the PRs merged since."""

import re
import sys

RANK = {"patch": 1, "minor": 2, "major": 3}
RELEASE_TAG = re.compile(r"v(\d+)\.(\d+)\.(\d+)")
USAGE = (
    "usage: next_version.py latest             (tags on stdin, one per line)\n"
    "       next_version.py next <vX.Y.Z tag>  (merged PRs on stdin: number, then labels, tab-separated)"
)


def latest_release(tags):
    """Return the highest vX.Y.Z tag by version, or None when there is none."""
    releases = [tag.strip() for tag in tags if RELEASE_TAG.fullmatch(tag.strip())]
    return max(releases, key=lambda tag: tuple(map(int, RELEASE_TAG.fullmatch(tag).groups())), default=None)


def pr_labels(lines):
    """Map each PR number to its labels, from lines holding a number then labels, tab-separated."""
    prs = {}
    for line in lines:
        number, *labels = line.rstrip("\r\n").split("\t")
        if number:
            prs[number] = [label for label in labels if label]
    return prs


def next_version(latest_tag, labels):
    """Return the next X.Y.Z, or None when the labels ask for no release.

    Raises ValueError when latest_tag is not a vX.Y.Z tag: the first release is tagged by hand.
    """
    match = RELEASE_TAG.fullmatch(latest_tag or "")
    if match is None:
        raise ValueError(f"'{latest_tag}' is not a vX.Y.Z release tag")
    ranks = [RANK[label.lower()] for label in labels if label.lower() in RANK]
    if not ranks:
        return None
    major, minor, patch = map(int, match.groups())
    kind = max(ranks)
    if kind == RANK["major"]:
        return f"{major + 1}.0.0"
    if kind == RANK["minor"]:
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def main(args, stdin):
    if args == ["latest"]:
        print(latest_release(stdin) or "")
        return
    if len(args) == 2 and args[0] == "next":
        prs = pr_labels(stdin)
        for number, labels in prs.items():
            print(f"#{number}: {' '.join(labels) or 'no labels'}", file=sys.stderr)
            if not labels:
                print(f"::warning::#{number} was merged without labels, so it asks for no release.", file=sys.stderr)
        # Prints an empty line when no release is due.
        print(next_version(args[1], [label for labels in prs.values() for label in labels]) or "")
        return
    sys.exit(USAGE)


if __name__ == "__main__":
    try:
        main(sys.argv[1:], sys.stdin)
    except ValueError as error:
        sys.exit(f"next_version.py: {error}")
