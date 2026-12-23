---
name: test-driven-development
description: Use when the user requests test-first implementation or the confirmed plan explicitly makes a failing regression test part of the task.
---

# Test-Driven Development

Use this skill when the task authorizes test-first work. It does not make tests mandatory for every code change.

1. Inspect the project's existing test framework and nearby tests. Follow AGENTS.md test filters, count limits, and editor safety rules.
2. Write one focused test that expresses the requested behavior or regression. Do not alter production code to make the test easier to pass.
3. Run only the authorized test filter and confirm it fails for the intended reason. If the filter is invalid or the failure is unrelated, stop and correct the test setup; never fall back to the full suite.
4. Make the smallest production change that passes the test. Re-run the same bounded test and any expressly authorized related checks.
5. Refactor only while the tests remain green and the scope stays unchanged. Report the exact tests run and any untested areas.

If the user or plan did not authorize adding or running tests, use an appropriate non-test check or state that behavior was not runtime-tested. Do not create a test solely to satisfy this skill.

## 引入的 TDD 方法

可吸收 red-green-refactor 的反馈循环，但测试必须使用真实非空的 testClass 或 testMethod，声明范围和最大数量，并设置 includePassingTests=true。
