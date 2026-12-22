() => {
 const roots=document.querySelectorAll('#aod-offer,#aod-pinned-offer,#aod-offer-list .aod-offer,#mbc .mbc-offer-row,#moreBuyingChoices_feature_div .mbc-offer-row,#olp_feature_div .olpOffer')
 const names=new Set()
 const visible=e=>e && e.getClientRects().length>0 && getComputedStyle(e).visibility!=='hidden'
 let count=0
 for (const r of roots) {
   if (!visible(r)) continue
   count++
   const a=[...r.querySelectorAll('#aod-offer-soldBy a, [id*="soldBy"] a, .olpSellerName a, a[href*="seller="], .mbcMerchantName, #aod-offer-soldBy .a-col-right, .olpSellerName')].find(visible)
   const t=(a?.innerText||r.querySelector('#aod-offer-soldBy')?.innerText||'').replace(/\s+/g,' ').replace(/^\s*Sold by\s*:?\s*/i,'').replace(/\s+\(\d[\d,]* ratings?\).*$/i,'').trim()
   if (t && t.length<115 && !/^(details|see more|ships from|learn more)$/i.test(t)) names.add(t)
 }
 return [count,[...names]]
}
