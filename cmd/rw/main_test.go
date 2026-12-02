package main

import (
	"bytes"
	"testing"
)

func TestUsageAndUnknownCommandsGoToStandardError(t *testing.T) {
	for _, args := range [][]string{nil, {"dance"}} {
		var standardOut, standardError bytes.Buffer

		code := run(args, &standardOut, &standardError)

		if code != 2 || standardOut.Len() != 0 || standardError.Len() == 0 {
			t.Errorf("%v: exit %d, stdout %q, stderr %q", args, code, standardOut.String(), standardError.String())
		}
	}
}
