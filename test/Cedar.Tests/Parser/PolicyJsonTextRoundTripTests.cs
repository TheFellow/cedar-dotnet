using System;
using System.Text.Json;
using Cedar.Core;
using Xunit;

namespace Cedar.Tests.Parser;

public sealed class PolicyJsonTextRoundTripTests
{
    private static readonly string[] JsonSeeds =
    [
        // 0356561c754020e6ba9b47ef0a4a956b85d637dd-policy0.json
        """{"effect":"permit","principal":{"op":"in","entity":{"type":"qm333","id":"\u0001\u0015\u0000\u0000\u0000\u0000\u0000@\u0000\u0000\u0000\u0000"}},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"qm333","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"||":{"left":{"in":{"left":{"Value":{"__entity":{"type":"qm333","id":"\u0001\u0015\u0000\u0000\u0000\u0000\u0000@\u0000\u0000\u0000\u0000"}}},"right":{"Value":{"__entity":{"type":"iY","id":"Debian "}}}}},"right":{"in":{"left":{".":{"left":{"Var":"action"},"attr":"w"}},"right":{".":{"left":{"Var":"resource"},"attr":"w"}}}}}}}},"right":{"if-then-else":{"if":{"in":{"left":{".":{"left":{"Var":"action"},"attr":"w"}},"right":{".":{"left":{"Var":"principal"},"attr":"w"}}}},"then":{"||":{"left":{"Value":true},"right":{"==":{"left":{"Value":9223372036854775807},"right":{"Value":9223372036854775807}}}}},"else":{"in":{"left":{".":{"left":{"Var":"action"},"attr":"w"}},"right":{".":{"left":{"Var":"action"},"attr":"w"}}}}}}}},"right":{"in":{"left":{".":{"left":{".":{"left":{"Var":"action"},"attr":"w"}},"attr":"w"}},"right":{".":{"left":{".":{"left":{"Var":"action"},"attr":"w"}},"attr":"w"}}}}}}}],"annotations":{"Ae500000o05":""}}""",
        // 0be13e4d50e0cdbbf9ad9acf47bfc185d48d9b1c-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"in","entities":[{"type":"Action","id":"action"},{"type":"Action","id":"action"}]},"resource":{"op":"==","entity":{"type":"a","id":"."}},"conditions":[{"kind":"when","body":{"&&":{"left":{"Value":true},"right":{"containsAny":{"left":{"Set":[{"Record":{"":{"duration":[{"Value":"-1d1h1m1s1ms"}]},"\u0000\t\u0001\u0000\u0000":{"duration":[{"Value":"-1d1h1m277076930068481s1ms"}]},"\u0019\u0019\u0019\u0019\u0019\u0019\u0019\u0019\u0019":{"duration":[{"Value":"-1d1h1m1s1873497444986126335ms"}]}}}]},"right":{"if-then-else":{"if":{"!":{"arg":{"<":{"left":{"offset":[{"datetime":[{"Value":"6425-02-26T01:59:51.422+0015"}]},{"duration":[{"Value":"-1d1157442768679669923h17m16777215s"}]}]},"right":{"datetime":[{"Value":"0000-01-01"}]}}}}},"then":{"Set":[]},"else":{"Set":[]}}}}}}}}]}""",
        // 1234779eb55b7af4880ff2b9f9af7c31f53a850e-policy0.json
        """{"effect":"forbid","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"isInRange":[{"if-then-else":{"if":{"<":{"left":{"duration":[{"Value":"14566400h7168m"}]},"right":{"duration":[{"Value":"0ms"}]}}},"then":{"ip":[{"Value":"0.0.0.0"}]},"else":{"ip":[{"Value":"0.0.0.0"}]}}},{"ip":[{"Value":"0.0.0.0"}]}]}}},"right":{"Value":false}}}}]}""",
        // 23a81509c8d0f3858b8e89a39a6d796d7b5d1ab2-policy0.json
        """{"effect":"forbid","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":""}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"isMulticast":[{"getTag":{"left":{"Value":{"__entity":{"type":"tB","id":""}}},"right":{".":{"left":{"Var":"principal"},"attr":"cz333333"}}}}]}}},"right":{"isMulticast":[{".":{"left":{"Value":{"__entity":{"type":"r33nB333335000333","id":""}}},"attr":"r"}}]}}},"right":{"greaterThan":[{"decimal":[{".":{"left":{"Var":"action"},"attr":"f"}}]},{"decimal":[{".":{"left":{"Var":"action"},"attr":"f"}}]}]}}}}],"annotations":{"xdddddddd":""}}""",
        // 26ae6233219c514e6f54ef058624a2abea5439bb-policy0.json
        """{"effect":"forbid","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"==":{"left":{"toDate":[{"toDate":[{"datetime":[{"Value":"2942-05-23"}]}]}]},"right":{"offset":[{"offset":[{"datetime":[{"Value":"3456-05-23"}]},{"duration":[{"Value":"3399988123389603632ms"}]}]},{"toTime":[{"datetime":[{"Value":"3456-05-23"}]}]}]}}}}},"right":{"==":{"left":{"toDate":[{"if-then-else":{"if":{"Value":true},"then":{"offset":[{"datetime":[{"Value":"6302-03-21T14:26:26-1126"}]},{"duration":[{"Value":"0ms"}]}]},"else":{"datetime":[{"Value":"0000-01-01"}]}}}]},"right":{"datetime":[{"Value":"0000-01-01"}]}}}}}}]}""",
        // 2a584e8f29b0fadb0ce11752d8d535747abb7bfe-policy0.json
        """{"effect":"forbid","principal":{"op":"is","entity_type":"a","in":{"entity":{"type":"a","id":""}}},"action":{"op":"==","entity":{"type":"Action","id":"action"}},"resource":{"op":"is","entity_type":"a","in":{"entity":{"type":"a","id":""}}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"!":{"arg":{"<":{"left":{"-":{"left":{"-":{"left":{"Value":-8466908584544796544},"right":{"Value":9187201950435737471}}},"right":{"+":{"left":{"Value":9187201950435737471},"right":{"Value":9187201950434557823}}}}},"right":{"+":{"left":{"+":{"left":{"Value":9187201950435737471},"right":{"Value":9187201950435737471}}},"right":{"+":{"left":{"Value":-7740561707282565464},"right":{"Value":41944173871366125}}}}}}}}}}},"right":{"Value":false}}},"right":{"in":{"left":{"Var":"resource"},"right":{"Var":"principal"}}}}}}]}""",
        // 43b53abed27e208a9db1be478e12b32ce2ff48e7-policy0.json
        """{"effect":"permit","principal":{"op":"is","entity_type":"a"},"action":{"op":"==","entity":{"type":"Action","id":"action"}},"resource":{"op":"is","entity_type":"a"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"lessThanOrEqual":[{"decimal":[{".":{"left":{"Var":"principal"},"attr":"s00"}}]},{"decimal":[{".":{"left":{"Var":"principal"},"attr":"s00"}}]}]}}},"right":{"hasTag":{"left":{"Var":"principal"},"right":{"if-then-else":{"if":{"Value":true},"then":{"if-then-else":{"if":{"Value":true},"then":{"Value":""},"else":{"Value":""}}},"else":{".":{"left":{"Var":"action"},"attr":"s00"}}}}}}}},"right":{"like":{"left":{".":{"left":{"Value":{"__entity":{"type":"a","id":"{{{\u0011"}}},"attr":"s00"}},"pattern":[]}}}}}]}""",
        // 441d000089441ae32f6c97dd134d5b773d9dcffc-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"All"},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"like":{"left":{"Value":""},"pattern":[]}}}},"right":{"greaterThanOrEqual":[{"if-then-else":{"if":{"in":{"left":{"Var":"principal"},"right":{"Var":"principal"}}},"then":{"decimal":[{"Value":"7192795045009.8176"}]},"else":{"decimal":[{"Value":"0.0"}]}}},{"decimal":[{"Value":"0.0"}]}]}}},"right":{"Value":false}}}}]}""",
        // 4aaed2249de7acb19450addfca316fef748cece6-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"==","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"in":{"left":{"Value":{"__entity":{"type":"r3333333333::r::r3::r::r::Z::gA0Pqqqqj","id":""}}},"right":{"if-then-else":{"if":{"getTag":{"left":{"Var":"resource"},"right":{"Value":""}}},"then":{"if-then-else":{"if":{"Value":true},"then":{"Var":"resource"},"else":{"Var":"resource"}}},"else":{"if-then-else":{"if":{"Value":true},"then":{"Var":"resource"},"else":{"Var":"resource"}}}}}}}}},"right":{"getTag":{"left":{"if-then-else":{"if":{"getTag":{"left":{"Var":"principal"},"right":{"Value":""}}},"then":{"if-then-else":{"if":{"Value":true},"then":{"Var":"resource"},"else":{"Var":"resource"}}},"else":{"Var":"resource"}}},"right":{"Value":"A!!%"}}}}}}]}""",
        // 4d4bf1925913d8cc9a4c92c4f877461104510493-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"r::j::Action","id":"action"}},"resource":{"op":"==","entity":{"type":"r::j::J","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"has":{"left":{"Value":{"__entity":{"type":"r::j::J","id":"PPPPP\u0000M"}}},"attr":"A"}}}},"right":{"is":{"left":{"getTag":{"left":{"getTag":{"left":{"Var":"principal"},"right":{"Value":"\u0000\u0000rr\u0000\u0000"}}},"right":{"Value":"\u0000\u0000rr\u0000\u0000"}}},"entity_type":"r::j::J"}}}},"right":{"&&":{"left":{"&&":{"left":{"has":{"left":{"Var":"action"},"attr":"\u0000\u0000rr\u0000\u0000"}},"right":{"hasTag":{"left":{"Var":"principal"},"right":{"Value":"\u0000\u0000rr\u0000\u0000"}}}}},"right":{"Value":false}}}}}}]}""",
        // 4e26bc03b59add9c43cab590a54c5411a64ee20a-policy0.json
        """{"effect":"permit","principal":{"op":"in","entity":{"type":"a","id":""}},"action":{"op":"==","entity":{"type":"Action","id":"action"}},"resource":{"op":"in","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"||":{"left":{"||":{"left":{"Value":false},"right":{"contains":{"left":{"Set":[]},"right":{"duration":[{"Value":"1m"}]}}}}},"right":{"containsAny":{"left":{"Set":[{"Value":true},{"Value":false}]},"right":{"Set":[{"Value":false},{"Value":false}]}}}}}}},"right":{"contains":{"left":{"Set":[]},"right":{"toTime":[{"datetime":[{"Value":""}]}]}}}}}}]}""",
        // 7dd6cce7878261bf900dd65167ebb10833200f4e-policy0.json
        """{"effect":"forbid","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"!":{"arg":{"<=":{"left":{"if-then-else":{"if":{"!":{"arg":{"<=":{"left":{"Value":1736164148113840152},"right":{"Value":1736164148113840152}}}}},"then":{"if-then-else":{"if":{"Value":false},"then":{"Value":1736164148113840152},"else":{"Value":1736164148113840152}}},"else":{"if-then-else":{"if":{"Value":false},"then":{"Value":1736164148113840152},"else":{"Value":-213308007251969}}}}},"right":{".":{"left":{"Record":{"\ue249":{"Value":-4919131968573079553}}},"attr":"\ue249"}}}}}}}},"right":{"has":{"left":{"Record":{"":{"Record":{"":{"Value":-54606849856503809},"\u000f\u000f\u000f\u000f\u000f\u000f\u000f\u000f":{"duration":[{"Value":"-1d2676587334983483391h1736178497818535205m"}]},"%":{"Var":"principal"},"%%%%":{"Value":0},"%%%%%%%%%%":{"Value":0},"%%%%%%%%%%\u0000\u0000\u0000":{"duration":[{"Value":"0ms"}]},"%%%%%%%%%%%%%%%%%%%%%":{"Var":"principal"},"%%%%%%%%%%%-%%%%%%%":{"duration":[{"Value":"0ms"}]},"%%%%%%%%%-%%%%%%%%%%%%%%%%%%%":{"ip":[{"Value":"0.0.0.0"}]},"//////":{"Value":false},"///////////":{"duration":[{"Value":"0ms"}]},"[":{"duration":[{"Value":"0ms"}]}}},"663":{"decimal":[{"Value":"0.0"}]}}},"attr":""}}}},"right":{"Value":false}}}}]}""",
        // 80e62d2cccf47787d80d8c28b853e7535e35506b-policy0.json
        """{"effect":"forbid","principal":{"op":"==","entity":{"type":"a","id":""}},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"Value":true},"right":{"==":{"left":{"durationSince":[{"toDate":[{"offset":[{"datetime":[{"Value":"3311-04-19"}]},{"duration":[{"Value":"9223372036854775807ms"}]}]}]},{"offset":[{"datetime":[{"Value":"8830-11-05T22:10:10-1010"}]},{"duration":[{"Value":"9223372036854775807d9223372036854775807h9223372038554775807s9223372036854775807ms"}]}]}]},"right":{"toTime":[{"offset":[{"datetime":[{"Value":"8830-11-05T22:10:10-1010"}]},{"duration":[{"Value":"9223372036854775807ms"}]}]}]}}}}}}],"annotations":{"T":"","n0W000740000L":""}}""",
        // 872fe71f9e65651cf0a3825e92e33ade47e9f001-policy0.json
        """{"effect":"permit","principal":{"op":"==","entity":{"type":"a","id":""}},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"||":{"left":{"&&":{"left":{"!":{"arg":{"<=":{"left":{"datetime":[{"Value":"8123-04-21T15:15:15-0550"}]},"right":{"offset":[{"datetime":[{"Value":"5535-04-08T15:15:15.535+0015"}]},{"duration":[{"Value":"-1d1h18767513911295m8549088761238974191ms"}]}]}}}}},"right":{"!":{"arg":{"Value":true}}}}},"right":{"!":{"arg":{"!":{"arg":{"Value":true}}}}}}}}},"right":{"!":{"arg":{"contains":{"left":{"Set":[]},"right":{"Value":true}}}}}}}}]}""",
        // 89f184bacb658953e68b8d633a2122a4a30ab859-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"==":{"left":{"is":{"left":{"Value":{"__entity":{"type":"a","id":""}}},"entity_type":"a"}},"right":{"==":{"left":{"is":{"left":{"Var":"principal"},"entity_type":"a"}},"right":{"!":{"arg":{"Value":true}}}}}}}}},"right":{"==":{"left":{"duration":[{"Value":"-7172709d"}]},"right":{"duration":[{"Value":"0ms"}]}}}}},"right":{"Value":false}}}}]}""",
        // a411ca6643b29183d9ea3859819cbb19339b0570-policy0.json
        """{"effect":"forbid","principal":{"op":"==","entity":{"type":"a","id":"\u0000\u0000"}},"action":{"op":"in","entities":[{"type":"Action","id":"action"},{"type":"Action","id":"action"}]},"resource":{"op":"==","entity":{"type":"a","id":"\u0000\u0000"}},"conditions":[{"kind":"when","body":{"&&":{"left":{"Value":true},"right":{"if-then-else":{"if":{"if-then-else":{"if":{"containsAll":{"left":{"Set":[]},"right":{"Set":[]}}},"then":{"==":{"left":{"Var":"action"},"right":{"Var":"action"}}},"else":{"==":{"left":{"Var":"action"},"right":{"Var":"action"}}}}},"then":{"containsAll":{"left":{"Set":[{"ip":[{"Value":"3300::afaf:afaf:afaf:afaf:afaf/126"}]},{"ip":[{"Value":"ffff:ffff:ffff:ffff:ffff:ffff:ffaf:afaf"}]},{"ip":[{"Value":"210.210.210.210"}]}]},"right":{"Set":[{"datetime":[{"Value":"3970-07-25T18:30:55.975+1055"}]},{"offset":[{"datetime":[{"Value":"4975-04-18T17:17:17.369Z"}]},{"duration":[{"Value":"53480249012846768ms"}]}]}]}}},"else":{"isLoopback":[{"ip":[{"Value":""}]}]}}}}}}]}""",
        // c3e46699e95ae0f17a1bff967c3e30ba777a41d6-policy0.json
        """{"effect":"forbid","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"==","entity":{"type":"a","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"Value":true},"right":{"<=":{"left":{"-":{"left":{"-":{"left":{"Value":159657022084036407},"right":{"Value":1447040865036926976}}},"right":{"toMilliseconds":[{"duration":[{"Value":"86240793620ms"}]}]}}},"right":{"toMilliseconds":[{"duration":[{"Value":"5140ms"}]}]}}}}}}]}""",
        // c9507c3b105c1abd2a3d883e42e652e919218905-policy0.json
        """{"effect":"permit","principal":{"op":"==","entity":{"type":"a","id":""}},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"<":{"left":{"+":{"left":{"+":{"left":{"Value":38098255511968346},"right":{"Value":86502973690544128}}},"right":{"Value":-104462194573249}}},"right":{".":{"left":{"Record":{"\u0000Q":{"Value":6510615558205938431}}},"attr":"\u0000Q"}}}}}},"right":{"<":{"left":{"+":{"left":{"+":{"left":{"Value":-1012762423792221094},"right":{"Value":-1012762419733073423}}},"right":{"neg":{"arg":{"Value":-1012762419733073423}}}}},"right":{"neg":{"arg":{"neg":{"arg":{"Value":-1012916742202985999}}}}}}}}}}],"annotations":{"A":""}}""",
        // d42c58e1855a12ce69371f9a051a08c31d64c26e-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"in","entity":{"type":"Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"isMulticast":[{"ip":[{"Value":"Y\u0000"}]}]}}},"right":{"isIpv4":[{"ip":[{"Value":"."}]}]}}},"right":{"<":{"left":{"toHours":[{"durationSince":[{"datetime":[{"Value":"9471-04-08T15:15:04Z"}]},{"datetime":[{"Value":"0000-01-01"}]}]}]},"right":{"Value":0}}}}}}]}""",
        // f199d7f2eac364b3a0e2b222a79e615591a78896-policy0.json
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"==","entity":{"type":"D::Action","id":"action"}},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"contains":{"left":{"Set":[{"==":{"left":{"Value":false},"right":{"Value":false}}},{"Value":false}]},"right":{"||":{"left":{"if-then-else":{"if":{"Value":false},"then":{"Value":false},"else":{"Value":true}}},"right":{"lessThan":[{"decimal":[{"Value":"-846380023258342.9866"}]},{"decimal":[{"Value":"-846380023258342.9866"}]}]}}}}}}},"right":{"Value":false}}},"right":{"Value":false}}}}]}"""
    ];

    private static readonly string[] CorpusSeeds =
    [
        // 0764f4db830ba1d1
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"All"},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"isInRange":[]}}]}""",
        // 366bae40866a59d3
        """{"effect":"permit","principal":{"op":"==","entity":{"type":"A","id":""}},"action":{"op":"in"},"resource":{"op":"All"},"conditions":[{"kind":"when","body":{"&&":{"left":{"&&":{"left":{"Value":true},"right":{"*":{"left":{"*":{"left":{"*":{"left":{"Value":0},"right":{"Value":0}}},"right":{"Value":0}}},"right":{".":{"left":{"Record":{"\u0fe0":{"Value":0}}},"attr":""}}}}}},"right":{"*":{"left":{"*":{"left":{"*":{"left":{"Value":0},"right":{"Value":0}}},"right":{"neg":{"arg":{"Value":0}}}}},"right":{"neg":{"arg":{"neg":{"arg":{"Value":0}}}}}}}}}}]}""",
        // 3e13945984300e20
        """{"effect":"permit","principal":{"op":"All"},"action":{"op":"in"},"resource":{"op":"==","entity":{"type":"A","id":""}},"conditions":[{"kind":"when","body":{"&&":{"left":{"Value":true},"right":{"contains":{"left":{"Set":[{"Record":{"\ufffd":{"duration":[]}}}]},"right":{"Set":[]}}}}}}]}"""
    ];

    public static TheoryData<string> JsonSeedData
    {
        get
        {
            TheoryData<string> data = new();
            foreach (string json in JsonSeeds)
            {
                data.Add(json);
            }

            return data;
        }
    }

    public static TheoryData<string> RoundTripData
    {
        get
        {
            TheoryData<string> data = new();
            foreach (string cedar in FuzzSeedTests.PolicySeeds)
            {
                try
                {
                    data.Add(Policy.UnmarshalCedar(cedar).MarshalJson());
                }
                catch (AggregateException)
                {
                    continue;
                }
                catch (ArgumentException)
                {
                    continue;
                }
            }

            foreach (string json in JsonSeeds)
            {
                data.Add(json);
            }

            foreach (string json in CorpusSeeds)
            {
                data.Add(json);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(JsonSeedData))]
    public void JsonSeeds_UnmarshalSuccessfully(string json)
    {
        Policy.UnmarshalJson(json);
    }

    [Theory]
    [MemberData(nameof(RoundTripData))]
    public void JsonToText_RoundTripIsStable(string json)
    {
        Policy policy;
        try
        {
            policy = Policy.UnmarshalJson(json);
        }
        catch (JsonException)
        {
            return;
        }

        string textA = policy.MarshalCedar();
        Policy reparsed;
        try
        {
            reparsed = Policy.UnmarshalCedar(textA);
        }
        catch (Exception exception)
        {
            Assert.Fail($"UnmarshalCedar({textA}): {exception}");
            return;
        }

        Assert.Equal(textA, reparsed.MarshalCedar());
    }
}
